# Service catalogue and workflow — relational database design

**Status:** Phase 2 design proposal; not implemented or deployed. Business-process content, role mappings, SLA interpretations, retention periods and calendars remain subject to business-owner approval. No workflow in the draft workbook is considered production-ready.

## 1. Scope and compatibility

The Workflow service owns this model in SQL Server through `WorkflowDbContext`. Identity remains authoritative for users, roles, membership and organizational units; Administration remains authoritative for ABP permissions and audit infrastructure. Identifiers crossing those boundaries are external references, not cross-database foreign keys. File content remains in the existing external document storage; Workflow stores controlled references, not file bytes.

Existing `Service`, `ServiceCenter`, `Request` and `ServiceWorkflow*` models and APIs remain operational. The schema below uses **new catalogue and engine tables alongside them** rather than silently changing old records. A nullable, tenant-validated `LegacyServiceId` bridge enables explicit mapping to an existing `Service`; `LegacyRequestId` does the same for an existing `Request`. The names below are logical EF entity names; new SQL tables are named `WfCatalogServices`, `WfDefinitions`, etc., subject to the existing configured prefix/schema. They are distinct from existing tables even where the business name is similar. Do not assume the existing API starts using the new model without a separately tested adapter and rollout.

This document defines the target schema and mapping specification. Its C# fragments illustrate EF configuration; Phase 3 must implement actual entity classes, configurations, migrations, tests and API integration.

## 2. Conventions used throughout

* **Types:** `G` = `uniqueidentifier`; `S(n)` = `nvarchar(n)`; `T` = `nvarchar(max)`; `B` = `bit`; `I` = `int`; `L` = `bigint`; `D` = `decimal(19,4)`; `U` = `datetime2(7)` in UTC; `DATE` = `date`; `TIME` = `time(7)`. `?` means nullable. Unmarked columns are required. Dates called `At` are UTC except explicitly local calendar times. Names ending in `Key` are stable resource keys, never GUID-derived labels.
* **Common columns:** every new table has `Id G` primary key, nullable `TenantId G?` for ABP `IMultiTenant`, and non-null `TenantScopeId G`. Host scope is `00000000-0000-0000-0000-000000000000`; tenant scope is exactly `TenantId`. Prohibit that sentinel as a tenant ID. A check constraint enforces `(TenantId IS NULL AND TenantScopeId = zero) OR (TenantId IS NOT NULL AND TenantId = TenantScopeId AND TenantId <> zero)`. Set both fields through a single domain factory from `ICurrentTenant`; clients cannot supply scope. The sentinel is a partition discriminator, **not** an Identity tenant.
* Every table referenced by an internal FK has an alternate key `(TenantScopeId, Id)`. Internal FK notation `X -> Y` below means `(TenantScopeId, X) -> Y(TenantScopeId, Id)`, with `NO ACTION`/`Restrict`. An optional FK is omitted when `X` is null. For references requiring an additional owner/version match, use the composite FKs specified in section 7. Host and tenant data do not implicitly share rows; deliberate cross-scope sharing is out of scope.
* **Audit:** `A` means ABP `FullAuditedAggregateRoot<Guid>` or `FullAuditedEntity<Guid>` as appropriate: creation/modification/deletion timestamps and user IDs, `IsDeleted`, plus the ABP `ExtraProperties` and `ConcurrencyStamp` where the chosen ABP base class supplies them. Confirm generated columns against the actual ABP version. `C` means creation-audited immutable/append-only entity with `CreationTime U` and `CreatorId G?`; no user-facing update/delete. Audit timestamps use ABP clock. All tables additionally have the common tenant columns. Soft delete applies only to `A`; append-only records and immutable published children are retained.
* **Concurrency:** mutable aggregate roots and claimable tasks have SQL Server `rowversion` `RowVersion` for optimistic concurrency. Published definition/policy/calendar rows and their children are immutable, except explicitly permitted activation flags outside the immutable content. A DB transaction and aggregate-level authorization enforce this invariant; EF concurrency tokens alone do not provide immutability.
* **Enums:** store as `smallint` with explicit stable numeric values and database check constraints. Version publication status is fixed as `Draft = 0`, `Published = 1`; the other enum names below are a semantic contract, not ordinal values inferred from declaration order. Phase 3 assigns and documents their fixed values before migration; invalid values are rejected by constraints. String lengths and decimal scales below are maximum storage capacities, not business assumptions.
* An `A` table's natural-key uniqueness reserves codes even after soft deletion unless a filtered index is expressly stated. Hard deletes and cascades are disabled for references to operational or historical data. Retention and legal holds require a separate approved process.

## 3. Entity relationship diagram

The diagram omits common columns and secondary composite constraints for readability. All solid relationships represent tenant-scoped local FKs; external Identity references are shown separately in section 5.

```mermaid
erDiagram
    CatalogService ||--o{ ServiceOutcome : has
    CatalogService ||--o{ ServiceDetail : has
    CatalogService ||--o{ ServiceFieldDefinition : accepts
    CatalogService ||--o{ WorkflowDefinition : defines
    CatalogService ||--o{ ServiceRequest : receives
    CatalogService }o--o| SlaPolicy : defaults_to
    LocalizationResource ||--o{ LocalizationEntry : translates
    WorkflowDefinition ||--o{ WorkflowStep : contains
    WorkflowDefinition ||--o{ WorkflowTransition : contains
    WorkflowStep ||--o{ WorkflowStepRole : requires
    WorkflowStep ||--o{ WorkflowTransition : from
    WorkflowStep ||--o{ WorkflowTransition : to
    ConditionSet ||--o{ ConditionNode : contains
    WorkflowTransition }o--o| ConditionSet : evaluates
    SlaPolicy ||--o{ SlaPolicyVersion : versions
    SlaPolicyVersion ||--o{ SlaRule : contains
    SlaPolicyVersion }o--o| SlaCalendarVersion : uses
    SlaCalendar ||--o{ SlaCalendarVersion : versions
    SlaCalendarVersion ||--o{ SlaCalendarWindow : working_hours
    SlaCalendarVersion ||--o{ SlaCalendarException : exceptions
    SlaRule }o--o| ConditionSet : evaluates
    SlaRule ||--o{ SlaEscalation : escalates
    ServiceRequest ||--o{ RequestFieldValue : provides
    ServiceRequest ||--o{ WorkflowInstance : runs
    WorkflowDefinition ||--o{ WorkflowInstance : pins
    WorkflowInstance ||--o{ WorkflowToken : executes
    WorkflowToken ||--o{ WorkflowToken : forks
    WorkflowToken ||--o{ WorkflowTask : creates
    WorkflowInstance ||--o{ WorkflowTask : contains
    WorkflowTask ||--o{ WorkflowTaskAssignment : assigns
    WorkflowTask ||--o{ WorkflowTaskAction : receives
    WorkflowInstance ||--o{ WorkflowHistory : records
    WorkflowInstance ||--o{ WorkflowComment : contains
    WorkflowInstance ||--o{ WorkflowAttachment : contains
    WorkflowInstance ||--o{ SlaMeasurement : measures
    SlaMeasurement ||--o{ SlaPause : pauses
    SlaMeasurement ||--o{ SlaEscalationEvent : fires
    SourceDocument ||--o{ SourceReference : locates
    ImportBatch ||--o{ ImportRecord : reports
```

`LocalizationResource` is also referenced by key-bearing catalogue, workflow, role-display and SLA records; `SourceReference` has typed link tables described below. The many-to-many role-to-step relationship is `WorkflowStepRole`; role-to-user membership is maintained by ABP Identity, not replicated here.

## 4. Catalogue, organization and localization

`A`/`C` are defined in section 2. Every row below also has common tenant and primary-key columns.

| Entity | Audit | Additional properties | Internal references |
|---|---|---|---|
| `CatalogService` | A + rowversion | `Code S(128)`, `TitleKey S(256)`, `ActivitiesKey S(256)`, `OrganizationUnitId G`, `SlaPolicyId G?`, `IsActive B`, `DisplayOrder I`, `LegacyServiceId G?` | `SlaPolicyId -> SlaPolicy`; keys -> `LocalizationResource`; `LegacyServiceId` bridge discussed in section 7 |
| `ServiceOutcome` | A | `ServiceId G`, `LocalizationKey S(256)`, `SortOrder I` | `ServiceId -> CatalogService`; key -> `LocalizationResource` |
| `ServiceDetail` | A | `ServiceId G`, `LocalizationKey S(256)`, `SortOrder I` | `ServiceId -> CatalogService`; key -> `LocalizationResource` |
| `LocalizationResource` | A | `ResourceKey S(256)`, `ResourceKind S(32)`, `IsLocked B` | none |
| `LocalizationEntry` | A | `ResourceKey S(256)`, `Culture S(5)`, `Value T` | `(TenantScopeId, ResourceKey) -> LocalizationResource(TenantScopeId, ResourceKey)` |
| `RoleDisplay` | A | `RoleId G`, `DisplayNameKey S(256)` | key -> `LocalizationResource`; role is external |
| `ServiceFieldDefinition` | A | `ServiceId G`, `Code S(128)`, `LabelKey S(256)`, `DataType smallint`, `IsRequired B`, `SortOrder I`, `IsActive B` | `ServiceId -> CatalogService`; key -> `LocalizationResource` |

`CatalogService.OrganizationUnitId` is the ABP Identity `OrganizationUnit` ID; it is validated against Identity for the same tenant when set and used as a scope reference, not a local department copy. Users and roles may be members of multiple OUs. Whether assignment includes descendants, inherited roles or supervisors is a configured policy requiring business approval; authorization fails closed if Identity cannot validate scope. `RoleDisplay` supplies optional workflow-owned translations without modifying Identity role names.

Resource keys are case-normalized on write and compared consistently with an explicitly chosen SQL Server collation; localization cultures are canonical lower-case `en`, `fr`, `pt`. Every referenced resource must exist; English text is required to publish a definition and to activate a service. Runtime lookup falls back from the requested culture to English. A missing English value is a validation error, not a GUID or fabricated value. Lock keys and existing translations used by a published definition; creating a new version uses new keys for changed semantic text. Adding an absent translation may be allowed without changing execution semantics, but corrections to an existing published translation require an audited content revision and explicit approval. Cache by tenant/key/culture and invalidate after authorized writes.

`ServiceFieldDefinition` captures service-specific, typed input for conditions/SLA without hardcoding services. It is not a replacement for existing meeting-specific data; an adapter supplies approved built-in facts. Once referenced by any published workflow or SLA rule, the field's type, requiredness, code and choice set are frozen, including adding or deleting options. An incompatible change requires a new field code and a new workflow or policy version; do not mutate a referenced field in place. Separately approved presentation-only text revisions must not alter condition semantics. `DataType`: Boolean, Decimal, Text, Date, DateTime, or Choice. Choice domain and validation metadata, if needed, are separate `ServiceFieldOption` rows (below), not CSV.

| Entity | Audit | Additional properties | Internal references |
|---|---|---|---|
| `ServiceFieldOption` | A | `ServiceFieldId G`, `Code S(128)`, `LabelKey S(256)`, `SortOrder I`, `IsActive B` | `ServiceFieldId -> ServiceFieldDefinition`; key -> `LocalizationResource` |

## 5. Workflow definitions and roles

| Entity | Audit | Additional properties | Internal references |
|---|---|---|---|
| `WorkflowDefinition` | A + rowversion | `ServiceId G`, `Code S(128)`, `NameKey S(256)`, `DescriptionKey S(256)?`, `Version I`, `Status smallint`, `IsActive B`, `PublishedAt U?`, `PublishedByUserId G?` | `ServiceId -> CatalogService`; keys -> resources; publisher external |
| `WorkflowStep` | A | `DefinitionId G`, `Code S(128)`, `TitleKey S(256)`, `DescriptionKey S(256)?`, `StepType smallint`, `Sequence I`, `IsMandatory B`, `AllowReassignment B`, `EstimatedDuration D?`, `DurationUnit smallint?`, `IsActive B`, `SlaPolicyId G?`, `ParallelMode smallint?`, `MatchingParallelStepId G?` | `DefinitionId -> WorkflowDefinition`; `SlaPolicyId -> SlaPolicy`; matching step must be in same definition |
| `WorkflowTransition` | A | `DefinitionId G`, `Code S(128)`, `FromStepId G`, `ToStepId G`, `TransitionNameKey S(256)?`, `ActionCode S(64)`, `ConditionSetId G?`, `Priority I`, `IsDefault B` | definition; both steps in same definition; optional condition must belong to same definition, validated at publication; key -> resource |
| `WorkflowStepRole` | A | `DefinitionId G`, `StepId G`, `RoleId G`, `IsRequired B`, `AssignmentMode smallint`, `OrganizationScopeMode smallint` | step in same definition; `RoleId` external |
| `ConditionSet` | A | `DefinitionId G?`, `SlaPolicyVersionId G?`, `Code S(128)` | exactly one owner; owner -> definition or SLA version |
| `ConditionNode` | A | `ConditionSetId G`, `ParentNodeId G?`, `SortOrder I`, `NodeType smallint`, `FieldCode S(128)?`, `Operator smallint?`, `ValueType smallint?`, `TextValue S(1024)?`, `DecimalValue D?`, `BooleanValue B?`, `DateValue DATE?`, `DateTimeValue U?` | set; parent in same set |

Definition identity is `(ServiceId, Code, Version)`. `Status` = Draft or Published; deactivation stops new starts without modifying a published graph or existing instances. Starting an instance requires an active published version, and definition plus all steps, transitions, conditions and role bindings are frozen by the publish transaction. A new edit clones the graph to a new draft version. A policy and its calendar have independent immutable versions; instances pin the selected versions through `SlaMeasurement`.

`StepType` = Start, Task, Review, Approval, Rejection, Decision, Notification, Parallel or End. `ParallelMode` distinguishes Split and Join on a Parallel step; matching split/join references must be reciprocal and in the same graph. Token-based execution below supports independent active branches and nested parallel scopes; an unqualified single `CurrentStepId` is deliberately not used. Decision conditions, defaults, approvals, rejection and returns are represented by transitions, not by step order. For a given action evaluate ordered eligible conditions; a single default is fallback. `Sequence` is presentation order, not execution logic.

`AssignmentMode` = AnyEligible, SpecificAssigned, Supervisor, Manual or FirstAvailable. A definition contains role IDs, never a fixed user ID. `IsRequired` expresses responsibility; whether all required roles must complete or just one must be explicitly defined in the definition's publish rules before enabling such a workflow. `OrganizationScopeMode` is an explicit, approved policy such as exact OU or approved descendant OU; no implied manager lookup.

Condition AST: `NodeType` = And, Or, Not, Predicate; predicates use an allowlisted `FieldCode`, compatible typed `Operator`, and exactly one typed value where required. `IsNull` operators require no value. Node tree must have one root, no cycles, bounded depth/count and valid arity; fields must belong to the service or approved built-in fact registry. No SQL, arbitrary code or untrusted expressions. Drafts may be incomplete but publication fails closed. Values that cannot be represented, including unresolved free-text SLA rules, remain draft/manual rather than being guessed.

## 6. SLA policies, calendars and execution

### 6.1 SLA configuration

| Entity | Audit | Additional properties | Internal references |
|---|---|---|---|
| `SlaPolicy` | A + rowversion | `Code S(128)`, `DescriptionKey S(256)`, `IsActive B` | key -> resource |
| `SlaPolicyVersion` | A + rowversion | `PolicyId G`, `Version I`, `Status smallint`, `CalendarVersionId G?`, `PublishedAt U?`, `PublishedByUserId G?` | policy; optional calendar version |
| `SlaRule` | A | `PolicyVersionId G`, `Code S(128)`, `DescriptionKey S(256)`, `ConditionSetId G?`, `Priority I`, `IsDefault B`, `Scope smallint`, `AnchorEventCode S(128)`, `Direction smallint`, `Duration D?`, `DurationUnit smallint?`, `AllowPause B`, `IsManual B` | policy version; condition ownership validated at publication; key -> resource |
| `SlaCalendar` | A | `Code S(128)`, `NameKey S(256)` | key -> resource |
| `SlaCalendarVersion` | A + rowversion | `CalendarId G`, `Version I`, `Status smallint`, `TimeZoneId S(128)`, `PublishedAt U?` | calendar |
| `SlaCalendarWindow` | A | `CalendarVersionId G`, `DayOfWeek smallint`, `StartLocal TIME`, `EndLocal TIME` | calendar version |
| `SlaCalendarException` | A | `CalendarVersionId G`, `LocalDate DATE`, `IsClosed B`, `StartLocal TIME?`, `EndLocal TIME?`, `DescriptionKey S(256)?` | calendar version; optional key -> resource |
| `SlaEscalation` | A | `SlaRuleId G`, `Code S(128)`, `TriggerDirection smallint`, `Offset D`, `OffsetUnit smallint`, `RecipientRoleId G?`, `RecipientUserSource smallint`, `ActionCode S(64)`, `IsActive B` | rule; optional role external |

`Scope` = Service or Task; `Direction` = Before or After; `DurationUnit` = WorkingHours, WorkingDays, CalendarHours or CalendarDays. A working day means one configured local working date; the exact time-of-day convention, holiday overrides and DST handling must be specified and tested before publishing any working-day rule. A calendar version is required for working units. `AnchorEventCode` refers to a validated built-in event or configured typed date/datetime request field. Future anchors and deadlines before an event are supported. Select exactly one applicable rule by explicit priority, otherwise the single default; ties are invalid. Event facts and evaluation results must be captured at the time of calculation. Manual/negotiated rules have `IsManual = true` and no fabricated numeric duration. `SlaRule` conditional ranges use condition ASTs; overlap, unbounded ranges and boundaries require review rather than automatic repair.

`TimeZoneId` uses an IANA time-zone identifier; validation must resolve it on every supported Windows/Linux deployment with the runtime's time-zone data, failing publication if unavailable. Published calendar versions and their windows/exceptions are immutable. Exceptions override weekly windows; multiple non-overlapping exception intervals per date may replace the weekly hours, while a closed day must have no intervals. `StartLocal < EndLocal`; split overnight intervals explicitly. Hold the calendar-version root lock during all interval writes and publication so concurrent inserts cannot bypass overlap validation. Escalations are notifications/actions executed idempotently; role resolution happens at trigger time and must honor tenant and organization scope.

### 6.2 Requests and runtime

| Entity | Audit | Additional properties | Internal references |
|---|---|---|---|
| `ServiceRequest` | A + rowversion | `ServiceId G`, `LegacyRequestId G?`, `RequestNumber S(64)`, `RequesterUserId G`, `Subject S(512)`, `Description T?`, `Status smallint`, `SubmittedAt U?`, `CompletedAt U?`, `Priority smallint` | service; legacy bridge; requester external |
| `RequestFieldValue` | A | `ServiceRequestId G`, `ServiceFieldId G`, `TextValue S(1024)?`, `DecimalValue D?`, `BooleanValue B?`, `DateValue DATE?`, `DateTimeValue U?`, `OptionId G?` | request; field and option belong to request service/field |
| `WorkflowInstance` | A + rowversion | `ServiceId G`, `DefinitionId G`, `ServiceRequestId G`, `Version I`, `Status smallint`, `StartedAt U`, `CompletedAt U?`, `CorrelationId G` | definition and request must belong to same service |
| `WorkflowToken` | A + rowversion | `InstanceId G`, `DefinitionId G`, `StepId G`, `ParentTokenId G?`, `ForkGroupId G?`, `Status smallint`, `ArrivedAt U`, `CompletedAt U?` | instance/definition; step in definition; parent in same instance |
| `WorkflowTask` | A + rowversion | `InstanceId G`, `DefinitionId G`, `TokenId G`, `StepId G`, `Status smallint`, `Priority smallint`, `AssignedAt U?`, `DueAt U?`, `StartedAt U?`, `CompletedAt U?`, `CompletedByUserId G?` | token/instance/definition and step must agree; completer external |
| `WorkflowTaskAssignment` | A + rowversion | `TaskId G`, `UserId G`, `AssignedAt U`, `EndedAt U?`, `AssignmentType smallint`, `IsPrimary B`, `AssignedByUserId G?` | task; users external |
| `WorkflowTaskAction` | C | `InstanceId G`, `DefinitionId G`, `TaskId G`, `ActorUserId G`, `ActionCode S(64)`, `TransitionId G?`, `PerformedAt U`, `IdempotencyKey S(128)` | task in same instance and definition; transition in instance definition; actor external |
| `WorkflowHistory` | C | `InstanceId G`, `TaskId G?`, `UserId G?`, `Action S(128)`, `PreviousStatus S(64)?`, `NewStatus S(64)?`, `Comments T?`, `ActionDate U`, `EventId G` | instance; task in same instance; user external |
| `WorkflowComment` | C | `InstanceId G`, `TaskId G?`, `AuthorUserId G`, `Body T`, `Visibility smallint`, `CreatedAt U` | instance; task in same instance; author external |
| `WorkflowAttachment` | C | `InstanceId G`, `TaskId G?`, `UploadedByUserId G`, `StorageProvider S(64)`, `StorageObjectKey S(1024)`, `FileName S(255)`, `ContentType S(255)`, `SizeBytes L`, `ContentHash S(128)?`, `UploadedAt U` | instance; task in same instance; uploader external |
| `SlaMeasurement` | A + rowversion | `InstanceId G`, `TaskId G?`, `PolicyVersionId G`, `RuleId G`, `CalendarVersionId G?`, `AnchorEventCode S(128)`, `AnchorAt U?`, `DueAt U?`, `Status smallint`, `StartedAt U`, `StoppedAt U?`, `EvaluatedAt U`, `FactsSchemaVersion I?`, `EvaluationFacts T?` | instance; task in instance; rule in policy version; calendar-version match validated transactionally |
| `SlaPause` | C | `MeasurementId G`, `StartedAt U`, `EndedAt U?`, `Reason S(1024)`, `StartedByUserId G?`, `EndedByUserId G?` | measurement; users external; controlled close is the only permitted update |
| `SlaEscalationEvent` | C | `MeasurementId G`, `EscalationId G`, `ScheduledAt U`, `ProcessedAt U?`, `Status smallint`, `IdempotencyKey S(128)`, `LastError S(2048)?` | measurement; escalation must belong to measurement rule; controlled processing updates only |

`RequestFieldValue` must contain exactly the one typed value appropriate to the field, including option ownership; all required fields are checked at submission. The submission transaction snapshots relevant facts in `SlaMeasurement.EvaluationFacts` as a bounded, versioned canonical JSON document for audit only, not for core relationships or executable conditions; redact sensitive data according to policy. Schema version 1 is an object containing `fields` (field-code to typed value), `anchor` (event code and UTC timestamp or null), and `evaluatedAtUtc`; version and payload must be both present or both null. Store the immutable field definitions and option codes alongside the pinned policy and calendar versions. A configured limit and privacy policy must be agreed before deployment.

One request may have multiple instances, but an explicitly chosen policy determines which published workflow starts; no assumption that all definitions run. An instance stores its definition version redundantly as a historical assertion and must match its definition. Record the selection decision in `WorkflowHistory`. A task has one token and one step from its instance's definition. Tokens are immutable as to `InstanceId`, `DefinitionId` and `StepId`: on transition close the old token and create a new token at the next step, retaining fork scope. Each split creates a unique fork group and child tokens; a join advances exactly once when its configured matching split's required branches have arrived. Nested forks retain their parent scope. Enforce join, retry and task-action atomicity with a transaction, rowversion and unique idempotency keys; action retries return the original result. `WorkflowTaskAssignment` keeps assignment history; a filtered unique index permits at most one current primary assignee, not one assignee total.

An SLA measurement captures the exact published policy rule and calendar version. `DueAt` is the current calculated deadline and is nullable while an anchor/manual deadline is unavailable; `SlaPause` records intervals so adjustments are auditable. Exactly one open pause per measurement is enforced; pause/resume requires `AllowPause`. SLA rule changes create a new policy version and never rewrite old measurements. Future policy/calendar version selection, updates to request facts and deadline recalculation must be transactional and auditable. No SLA is treated as met or breached until its anchor and applicable rule are known.

### 6.3 Provenance and imports

| Entity | Audit | Additional properties | Internal references |
|---|---|---|---|
| `SourceDocument` | A | `DocumentName S(255)`, `ContentHash S(128)?`, `DocumentVersion S(128)?`, `StorageReference S(1024)?` | none |
| `SourceReference` | A | `SourceDocumentId G`, `PageStart I?`, `PageEnd I?`, `Section S(255)?`, `Notes S(2048)?`, `ValidationStatus smallint` | document |
| `ServiceSourceReference` | A | `ServiceId G`, `SourceReferenceId G` | service and reference |
| `OutcomeSourceReference` | A | `OutcomeId G`, `SourceReferenceId G` | outcome and reference |
| `DetailSourceReference` | A | `DetailId G`, `SourceReferenceId G` | detail and reference |
| `StepSourceReference` | A | `StepId G`, `SourceReferenceId G` | step and reference |
| `TransitionSourceReference` | A | `TransitionId G`, `SourceReferenceId G` | transition and reference |
| `SlaRuleSourceReference` | A | `SlaRuleId G`, `SourceReferenceId G` | rule and reference |
| `ImportBatch` | A + rowversion | `FileName S(255)`, `FileHash S(128)`, `StartedAt U`, `CompletedAt U?`, `Status smallint`, `Total I`, `Imported I`, `Updated I`, `Skipped I`, `Failed I`, `InitiatedByUserId G` | initiator external |
| `ImportRecord` | C | `BatchId G`, `SheetName S(128)`, `RowNumber I`, `EntityType S(128)`, `ExternalKey S(512)?`, `Result smallint`, `ErrorCode S(128)?`, `Message S(2048)?` | batch |

Provenance links are many-to-many, retaining source filename and page ranges without guessing. Additional typed links may be added when conditions/transitions need independent source citations. `ImportRecord` is one result per input row, with a unique `(BatchId, SheetName, RowNumber)` key; counters count rows, not generated child entities. A workbook-level validation failure is represented in the batch plus a record with an explicitly reserved row number 0. Row processing uses stable natural keys and transactions, no partial committed graph on failure; identity-role provisioning is a separate idempotent, retryable integration because it cannot share the Workflow database transaction. A role mapping that cannot be validated stays unresolved. Re-import cannot mutate published versions; it reports conflicts or creates a new draft after authorization. Import from `SLA_Rules1` is recognized explicitly and blank `SLA_Rules` is reported, not silently ignored.

## 7. Keys, relationships and integrity

### 7.1 Primary and alternate keys

Every table's primary key is `Id`; every internally referenced table additionally has unique alternate key `(TenantScopeId, Id)`. The following additional unique alternate keys support composite foreign keys. These keys contain only non-nullable columns, as required by EF Core:

| Principal | Alternate key beyond `(TenantScopeId, Id)` | Used for |
|---|---|---|
| `LocalizationResource` | `(TenantScopeId, ResourceKey)` | resource-key FKs from all tables in sections 4–6 |
| `CatalogService` | `(TenantScopeId, Id)` | catalogue-owned children |
| `WorkflowDefinition` | `(TenantScopeId, ServiceId, Id)` | same-service instance FK |
| `ServiceRequest` | `(TenantScopeId, ServiceId, Id)` | same-service instance FK |
| `WorkflowStep` | `(TenantScopeId, DefinitionId, Id)` | transition ends, role, token and matching step |
| `WorkflowTransition` | `(TenantScopeId, DefinitionId, Id)` | action -> transition |
| `ConditionNode` | `(TenantScopeId, ConditionSetId, Id)` | parent node |
| `WorkflowInstance` | `(TenantScopeId, DefinitionId, Id)` | token and task definition consistency |
| `WorkflowToken` | `(TenantScopeId, InstanceId, DefinitionId, StepId, Id)` | task -> token with matching step |
| `WorkflowToken` | `(TenantScopeId, InstanceId, Id)` | token -> parent in same instance |
| `WorkflowTask` | `(TenantScopeId, InstanceId, Id)` | comment, attachment, history and measurement |
| `WorkflowTask` | `(TenantScopeId, InstanceId, DefinitionId, Id)` | task action |
| `SlaRule` | `(TenantScopeId, PolicyVersionId, Id)` | measurement -> rule |
| `SlaEscalation` | `(TenantScopeId, SlaRuleId, Id)` | available for enforcing escalation/rule match if `RuleId` is added to escalation event |
| `ServiceFieldDefinition` | `(TenantScopeId, ServiceId, Id)` | enforce field/service consistency when dependent carries ServiceId |
| `ServiceFieldOption` | `(TenantScopeId, ServiceFieldId, Id)` | request value option/field match |

For all other local references in the entity tables use `(TenantScopeId, ForeignId) -> (TenantScopeId, Id)`. For composite exceptions:

* `WorkflowStep(DefinitionId, MatchingParallelStepId)` -> `WorkflowStep(DefinitionId, Id)` within tenant; transition `FromStepId` and `ToStepId`, step roles and token `StepId` -> `WorkflowStep(DefinitionId, Id)`.
* `WorkflowInstance(ServiceId, DefinitionId)` -> `WorkflowDefinition(ServiceId, Id)` and `(ServiceId, ServiceRequestId)` -> `ServiceRequest(ServiceId, Id)`; each prefixed with scope.
* `WorkflowToken(DefinitionId, InstanceId)` -> `WorkflowInstance(DefinitionId, Id)`; `(InstanceId, ParentTokenId)` -> token `(InstanceId, Id)`.
* `WorkflowTask(DefinitionId, InstanceId)` -> instance `(DefinitionId, Id)`; `(InstanceId, DefinitionId, StepId, TokenId)` -> token `(InstanceId, DefinitionId, StepId, Id)`; `(DefinitionId, StepId)` -> step `(DefinitionId, Id)`. The token FK enforces task/token step equality in the database.
* `WorkflowTaskAction(InstanceId, DefinitionId, TaskId)` -> task `(InstanceId, DefinitionId, Id)`; `(DefinitionId, TransitionId)` -> transition `(DefinitionId, Id)`. `WorkflowHistory`, `WorkflowComment`, `WorkflowAttachment` and `SlaMeasurement` use `(InstanceId, TaskId)` -> task `(InstanceId, Id)` where `TaskId` is present.
* `ConditionNode(ConditionSetId, ParentNodeId)` -> node `(ConditionSetId, Id)`; `SlaMeasurement(PolicyVersionId, RuleId)` -> rule `(PolicyVersionId, Id)`; `RequestFieldValue(ServiceFieldId, OptionId)` -> option `(ServiceFieldId, Id)` when present.

Tenant scope is the first component in every composite above. SQL Server skips a nullable composite FK when any dependent component is null. Explicit checks enforce required pairs and permitted nulls; optional references intentionally skip the FK only when their ID is null. The optional `ConditionSet` owner has mutually exclusive nullable owner columns. Since EF alternate keys cannot contain nullable properties, condition ownership is checked by the publication service and on each runtime load within the same tenant; do **not** claim it is enforced by an owner-specific composite FK. The same applies to the selected calendar matching a policy version, escalation belonging to a measurement's rule, request field belonging to the request's service, and a request instance's stored version matching its definition. Where stricter database enforcement is required, add non-null owner columns and suitable alternate keys in Phase 3 rather than relying on unsupported filtered-index FKs.

`LegacyServiceId` and `LegacyRequestId` are temporary bridge identifiers. Before adding an actual FK to existing tables, inspect production data, add and backfill the necessary tenant-scoped unique keys to the legacy principals, and verify orphans. Until then, they are optional external-to-this-model identifiers validated against the current tenant by the adapter, with no claimed database FK. Their use is disabled for unmapped or cross-tenant rows. Identity users, roles and OUs, storage objects and publisher IDs similarly have no local FK; verify validity and membership using the Identity service or an approved projection. An outage must not grant access.

### 7.2 Recommended unique indexes

All indexes below are prefixed with `TenantScopeId`. `U` means unique. All unfiltered keys reserve identifiers across soft deletion. The following filtered indexes use SQL Server predicates exactly as written, in addition to the tenant prefix. String key collation and normalization must be consistent across principals and dependents.

| Entity | Index columns and filter |
|---|---|
| `CatalogService` | U `(Code)`; U `(LegacyServiceId)` where `[LegacyServiceId] IS NOT NULL` |
| `ServiceOutcome`, `ServiceDetail` | U `(ServiceId, SortOrder)`; U `(ServiceId, LocalizationKey)` |
| `LocalizationResource` | U `(ResourceKey)` (alternate key) |
| `LocalizationEntry` | U `(ResourceKey, Culture)` |
| `RoleDisplay` | U `(RoleId)` |
| `ServiceFieldDefinition` | U `(ServiceId, Code)`; U `(ServiceId, SortOrder)` |
| `ServiceFieldOption` | U `(ServiceFieldId, Code)`; U `(ServiceFieldId, SortOrder)` |
| `WorkflowDefinition` | U `(ServiceId, Code, Version)`; optional U `(ServiceId, Code)` where `[Status] = 1 AND [IsActive] = 1 AND [IsDeleted] = 0` **only if** fixed enum value 1 is Published and product policy allows one active version per code. This does not imply only one workflow code per service. |
| `WorkflowStep` | U `(DefinitionId, Code)`; `(DefinitionId, Sequence)` non-unique |
| `WorkflowTransition` | U `(DefinitionId, Code)`; U `(DefinitionId, FromStepId, ActionCode, Priority)`; U `(DefinitionId, FromStepId, ActionCode)` where `[IsDefault] = 1 AND [IsDeleted] = 0` |
| `WorkflowStepRole` | U `(StepId, RoleId)` |
| `ConditionSet` | U `(DefinitionId, Code)` where `[DefinitionId] IS NOT NULL`; U `(SlaPolicyVersionId, Code)` where `[SlaPolicyVersionId] IS NOT NULL` |
| `ConditionNode` | U `(ConditionSetId, ParentNodeId, SortOrder)`; domain validation ensures one root and proper tree structure |
| `SlaPolicy`, `SlaCalendar` | U `(Code)` per entity |
| `SlaPolicyVersion`, `SlaCalendarVersion` | U `(PolicyId, Version)` or `(CalendarId, Version)` respectively |
| `SlaRule` | U `(PolicyVersionId, Code)`; U `(PolicyVersionId, Priority)`; U `(PolicyVersionId)` where `[IsDefault] = 1 AND [IsDeleted] = 0` |
| `SlaCalendarWindow` | U `(CalendarVersionId, DayOfWeek, StartLocal)` |
| `SlaCalendarException` | U `(CalendarVersionId, LocalDate, StartLocal)`; one closed row and no overlapping intervals are transactionally checked |
| `SlaEscalation` | U `(SlaRuleId, Code)` |
| `ServiceRequest` | U `(RequestNumber)`; U `(LegacyRequestId)` where `[LegacyRequestId] IS NOT NULL` |
| `RequestFieldValue` | U `(ServiceRequestId, ServiceFieldId)` |
| `WorkflowInstance` | U `(CorrelationId)` |
| `WorkflowTaskAssignment` | U `(TaskId, UserId)` where `[EndedAt] IS NULL AND [IsDeleted] = 0`; U `(TaskId)` where `[EndedAt] IS NULL AND [IsPrimary] = 1 AND [IsDeleted] = 0` |
| `WorkflowTaskAction` | U `(TaskId, IdempotencyKey)` |
| `WorkflowHistory` | U `(EventId)` |
| `SlaPause` | U `(MeasurementId)` where `[EndedAt] IS NULL` |
| `SlaEscalationEvent` | U `(MeasurementId, EscalationId)`; U `(IdempotencyKey)` |
| `ServiceSourceReference`, `OutcomeSourceReference`, `DetailSourceReference`, `StepSourceReference`, `TransitionSourceReference`, `SlaRuleSourceReference` | U on each pair of parent ID and source-reference ID |
| `ImportRecord` | U `(BatchId, SheetName, RowNumber)` |

### 7.3 Query indexes

These are starting recommendations; verify actual query plans and workload before adding covering columns. All are tenant-prefixed.

| Entity | Non-unique index |
|---|---|
| `CatalogService` | `(OrganizationUnitId, IsActive, DisplayOrder, Code)` |
| `LocalizationEntry` | `(Culture, ResourceKey)` for bulk culture resolution |
| `WorkflowDefinition` | `(ServiceId, Status, IsActive, Code, Version)` |
| `WorkflowTransition` | `(DefinitionId, FromStepId, ActionCode, Priority)`; `(DefinitionId, ToStepId)` |
| `WorkflowStepRole` | `(RoleId, StepId)` |
| `ServiceRequest` | `(RequesterUserId, Status, SubmittedAt)`; `(ServiceId, Status, SubmittedAt)` |
| `WorkflowInstance` | `(ServiceRequestId, Status)`; `(DefinitionId, Status)` |
| `WorkflowToken` | `(InstanceId, Status, ForkGroupId)` |
| `WorkflowTask` | `(InstanceId, Status)`; `(Status, DueAt, Priority)` |
| `WorkflowTaskAssignment` | `(UserId, EndedAt, TaskId)` |
| `WorkflowHistory` | `(InstanceId, ActionDate, Id)` |
| `WorkflowComment`, `WorkflowAttachment` | `(InstanceId, CreatedAt, Id)` for comment and `(InstanceId, UploadedAt, Id)` for attachment |
| `SlaMeasurement` | `(Status, DueAt)`; `(InstanceId, TaskId)` |
| `SlaEscalationEvent` | `(Status, ScheduledAt)` |
| `SourceReference` | `(SourceDocumentId, PageStart)` |
| `ImportBatch` | `(StartedAt, Status)` |

### 7.4 Check constraints and service invariants

SQL checks enforce tenant consistency, nonempty trimmed codes/keys, allowed culture and enum values; positive versions and sort orders; nonnegative durations, offsets and file sizes; valid temporal ordering when endpoints exist; page start >= 1 and page end >= start; local start < end; and exactly one `ConditionSet` owner. For `SlaRule`, manual implies null duration/unit; nonmanual requires both, with duration >= 0. `SlaCalendarException` requires either closed plus null times, or open plus both valid times. `WorkflowStep` requires duration and unit to be both null or both present; `ParallelMode` and matching step only on Parallel steps. `RequestFieldValue` requires exactly one typed value. Condition nodes enforce basic predicate/group shape; deeper type/arity/acyclic checks are domain validation. `WorkflowInstance.CompletedAt` and task completion dates must be compatible with status; action time and pause intervals must be chronologically valid. The SQL migration must use the final explicit enum values, not assumed numeric ordinals.

Publication under an exclusive aggregate transaction validates graph reachability, start/end, step/transition ownership, no unsupported ambiguous defaults or conditions, matching split/join structure, role and scope validity, localization, SLA/calendar versions and source review. No database check can prove all these graph-wide rules. Drafts remain editable; direct child CRUD cannot bypass publication guards. Runtime operations revalidate access and assignment, use unit-of-work transaction plus rowversion, and insert action/history in the same commit. External messages require an outbox/idempotent dispatch, not a distributed transaction disguised as a database transaction.

## 8. EF Core configuration specification

This is the mapping contract for **every** new entity, not a claim that mappings already exist. In Phase 3 add `DbSet` members to `IWorkflowDbContext`/`WorkflowDbContext`, implement one `IEntityTypeConfiguration<T>` per table, and apply them explicitly from `ConfigureWorkflow`. Follow the existing `ConfigureByConvention()` and `ConfigureMultiTenant()` pattern. Keep model, migration and SQL Server-generated DDL in sync. Do not expose `TenantScopeId`, rowversion or audited values as client-editable DTO properties.

| Mapping concern | Required configuration |
|---|---|
| Table and keys | `ToTable(<new unique physical name>, WorkflowDbProperties.DbSchema)`, `HasKey(x => x.Id)` and the composite `HasAlternateKey` entries in section 7.1. Use distinct names even if `WorkflowDbProperties.DbTablePrefix` changes. |
| ABP conventions | `ConfigureByConvention()` and `ConfigureMultiTenant()` on each tenant-aware entity. Use audited ABP base classes appropriate to section 2; prevent updates/deletes to append-only records through repositories and authorization. |
| Scope | `TenantId` nullable; `TenantScopeId` required. Add the common check as a named `ToTable(..., t => t.HasCheckConstraint(...))` constraint. Configure every internal FK with scope, including resource keys and self-FKs. |
| Scalars | Map every property using the exact nullability, maximum length, SQL type and precision in sections 4–6. `D` uses `HasPrecision(19, 4)`; dates use `HasColumnType("datetime2(7)")`, `date` and `time(7)`. Normalize values at domain boundaries; specify consistent collation for all key PK/FK columns. |
| Enums | `HasConversion<short>()`, `smallint`, and named allowed-value checks. Define and freeze numeric values in domain-shared enums prior to creating migration. |
| Version and concurrency | Configure each listed `RowVersion` using `.IsRowVersion().IsConcurrencyToken()` and return it for conditional writes. Retain the ABP concurrency stamp where inherited: EF checks both original values, SQL Server generates rowversion, and the ABP repository updates the stamp according to its convention. Neither token is set from an untrusted DTO. Handle both EF `DbUpdateConcurrencyException` and ABP-translated concurrency exceptions as conflicts; verify both in integration tests. |
| Relationships | `HasOne`/`WithMany`, `HasForeignKey`/`HasPrincipalKey` for the scoped and ownership composites in section 7.1. Use `DeleteBehavior.Restrict` for **all** proposed relationships, including self-references and localized resources; SQL Server migration must generate `NO ACTION`. Avoid cascade cycles and multiple cascade paths. |
| Indexes | Configure all indexes in sections 7.2–7.3, explicit database names and filtered predicates via `HasFilter`; filtered predicates use the finalized persisted enum constants. Avoid redundant duplicates of alternate-key indexes. |
| Global filters | Keep ABP tenant and soft-delete filters enabled. Direct SQL, background jobs, administrators disabling filters and imports must still bind the correct tenant scope and apply authorization. A filter is not a foreign-key constraint. |
| Aggregates | Root-lock workflow definition or SLA/calendar version before every child mutation and publish; synchronize using a database transaction/lock or equivalent proven concurrency strategy. Independent child `UpdateAsync` calls must not bypass the root state. |
| Provider-specific DDL | Use migrations for SQL Server checks, filtered indexes and collations. SQLite tests are useful for domain behavior but do not validate SQL Server filters, rowversion, check syntax or locking. |

### Illustrative scoped localization mapping

The following is implementation guidance, not a complete compilable replacement for the repository's configurations. The scope check is applied to **every** proposed table and given a unique constraint name per table.

```csharp
builder.Entity<LocalizationResource>(b =>
{
    b.ToTable("WfLocalizationResources", WorkflowDbProperties.DbSchema);
    b.ConfigureByConvention();
    b.ConfigureMultiTenant();
    b.HasKey(x => x.Id);
    b.HasAlternateKey(x => new { x.TenantScopeId, x.Id });
    b.Property(x => x.ResourceKey).IsRequired().HasMaxLength(256);
    b.HasAlternateKey(x => new { x.TenantScopeId, x.ResourceKey });
});

builder.Entity<LocalizationEntry>(b =>
{
    b.ToTable("WfLocalizationEntries", WorkflowDbProperties.DbSchema);
    b.ConfigureByConvention();
    b.ConfigureMultiTenant();
    b.HasKey(x => x.Id);
    b.Property(x => x.ResourceKey).IsRequired().HasMaxLength(256);
    b.Property(x => x.Culture).IsRequired().HasMaxLength(5);
    b.Property(x => x.Value).IsRequired();
    b.HasIndex(x => new { x.TenantScopeId, x.ResourceKey, x.Culture }).IsUnique();
    b.HasOne<LocalizationResource>().WithMany()
        .HasForeignKey(x => new { x.TenantScopeId, x.ResourceKey })
        .HasPrincipalKey(x => new { x.TenantScopeId, x.ResourceKey })
        .OnDelete(DeleteBehavior.Restrict);
});
```

### Illustrative definition-scoped transition and task concurrency

```csharp
builder.Entity<WorkflowStep>(b =>
{
    b.HasAlternateKey(x => new { x.TenantScopeId, x.DefinitionId, x.Id });
    b.HasIndex(x => new { x.TenantScopeId, x.DefinitionId, x.Code }).IsUnique();
});

builder.Entity<WorkflowTransition>(b =>
{
    b.HasOne<WorkflowStep>().WithMany()
        .HasForeignKey(x => new { x.TenantScopeId, x.DefinitionId, x.FromStepId })
        .HasPrincipalKey(x => new { x.TenantScopeId, x.DefinitionId, x.Id })
        .OnDelete(DeleteBehavior.Restrict);
    b.HasOne<WorkflowStep>().WithMany()
        .HasForeignKey(x => new { x.TenantScopeId, x.DefinitionId, x.ToStepId })
        .HasPrincipalKey(x => new { x.TenantScopeId, x.DefinitionId, x.Id })
        .OnDelete(DeleteBehavior.Restrict);
    b.HasIndex(x => new { x.TenantScopeId, x.DefinitionId, x.FromStepId, x.ActionCode })
        .IsUnique().HasFilter("[IsDefault] = 1 AND [IsDeleted] = 0");
});

builder.Entity<WorkflowTask>(b =>
{
    b.Property(x => x.RowVersion).IsRowVersion().IsConcurrencyToken();
    b.HasIndex(x => new { x.TenantScopeId, x.Status, x.DueAt, x.Priority });
});
```

These excerpts intentionally omit common mappings, checks, the remaining FKs and indexes; implement the entire specification above, not just the samples. In particular, EF migrations must create the tenant-scope checks and all composite keys before dependent FKs. Tests must verify their generated SQL and behavior.

## 9. Migration and deployment plan

1. Inventory deployed schemas, tenant layout, permissions and existing service/request/workflow data. Back up databases and rehearse rollback. Identify duplicate codes, orphan references and tenant mismatches; do not assume all environments match the snapshot.
2. Deploy additive tables, indexes and permissions using the existing Workflow EF migration and migrator patterns. Do not change legacy constraints or rewrite legacy data in the first migration. Verify on a SQL Server clone and for both host and tenant scopes.
3. Add deterministic, tenant-specific legacy mapping and a dry-run reconciliation report. Backfill only reviewed mappings. Do not interpret existing ordered steps as a complete published workflow; old instances continue under old code. No new instance runs a draft graph.
4. Import workbook records into drafts with source citations and unresolved errors. Resolve the filename discrepancy, role mappings, full PDF coverage, calendar/time-zone rules, SLA overlap and French/Portuguese content through business review. Preserve input provenance and avoid any invented data.
5. Introduce explicit compatibility/API adapters and authorization tests; release behind an operational switch. Only activate approved definitions and policy/calendar versions, and monitor both engines. Roll back traffic independently of schema; do not delete new audit or execution data during application rollback.
6. Plan any legacy cutover, archival or constraint tightening as a separate approved data migration after reconciliation and retention review. No `Down` migration should destroy production runtime/audit data without an explicit approved recovery plan.

## 10. Verification and open decisions

**Required automated tests:** tenant and host scope checks, same-tenant composite FKs, identity OU validation and outage fail-closed behavior; SQL Server unique/filtered indexes with soft deletion; localization fallback and locked published keys; graph publication/immutability and concurrent edits; parallel split/join and duplicate action/claim race; deterministic condition evaluation and rejected unsupported conditions; business-calendar DST/holidays and before-event calculations; SLA version pinning, pause/resume and escalation idempotency; import idempotency and cross-service partial failure; legacy API compatibility and migration rollback rehearsal. Test both SQL Server behavior and ABP unit-of-work/authorization paths.

**Still requiring a business/technical decision:**

* Whether departments correspond exactly to Identity OUs and whether descendant membership and role inheritance are permitted.
* Which published workflow is selected when a service has multiple active workflow codes, and whether multiple instances may be active concurrently.
* Whether `IsRequired` roles require all roles to act, a quorum, or an alternative policy; how supervisors and availability are determined.
* Exact working-day, time-zone, holidays, event-change, escalation and pause semantics; service-specific SLA ranges and missing values.
* Whether and how service-field revisions, requester input, comments and attachments must be retained, redacted, encrypted or legally held.
* How reviewer-approved translations and source document revisions are governed. The supplied PDFs have not yet been exhaustively compared with the workbook.
* Whether additional database-enforced owner matching beyond section 7.1 is needed; current explicitly identified cross-owner cases are application-validated.

**Phase 2 output only:** no entity classes, migrations, imports, workflow execution or Angular screens are implemented by this document.