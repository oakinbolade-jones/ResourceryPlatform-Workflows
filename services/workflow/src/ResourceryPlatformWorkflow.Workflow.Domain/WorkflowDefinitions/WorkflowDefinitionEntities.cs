using System;
using ResourceryPlatformWorkflow.Workflow.Catalogue;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace ResourceryPlatformWorkflow.Workflow.WorkflowDefinitions;

// Persistence model only: there is deliberately no publication or child CRUD API.
public class WorkflowDefinition : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public Guid? ServiceId { get; private set; }
    public string Code { get; private set; }
    public string NameKey { get; private set; }
    public string DescriptionKey { get; private set; }
    public int Version { get; private set; }
    public DefinitionStatus Status { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime? PublishedAt { get; private set; }
    public Guid? PublishedByUserId { get; private set; }
    public byte[] RowVersion { get; private set; }
    protected WorkflowDefinition() { }
    public WorkflowDefinition(Guid id, ICurrentTenant tenant, string code, string nameKey, int version, string descriptionKey = null)
        : this(id, tenant, (Guid?)null, code, nameKey, version, descriptionKey) { }
    public WorkflowDefinition(Guid id, ICurrentTenant tenant, Guid serviceId, string code, string nameKey, int version, string descriptionKey = null)
        : this(id, tenant, (Guid?)serviceId, code, nameKey, version, descriptionKey) { }
    public WorkflowDefinition(Guid id, ICurrentTenant tenant, Guid? serviceId, string code, string nameKey, int version, string descriptionKey = null) : base(CatalogueScope.Id(id))
    {
        (TenantId, TenantScopeId) = CatalogueScope.From(tenant);
        ServiceId = serviceId.HasValue ? CatalogueScope.Id(serviceId.Value) : null; Code = CatalogueScope.Key(code, 128); NameKey = CatalogueScope.Key(nameKey, 256);
        DescriptionKey = descriptionKey == null ? null : CatalogueScope.Key(descriptionKey, 256);
        Version = version > 0 ? version : throw new ArgumentOutOfRangeException(nameof(version));
        Status = DefinitionStatus.Draft;
    }
}

public class WorkflowStep : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public Guid DefinitionId { get; private set; }
    public string Code { get; private set; }
    public string TitleKey { get; private set; }
    public string DescriptionKey { get; private set; }
    public DefinitionStepType StepType { get; private set; }
    public int Sequence { get; private set; }
    public bool IsMandatory { get; private set; }
    public bool AllowReassignment { get; private set; }
    public decimal? EstimatedDuration { get; private set; }
    public DefinitionDurationUnit? DurationUnit { get; private set; }
    public bool IsActive { get; private set; }
    public Guid? SlaPolicyId { get; private set; }
    public DefinitionParallelMode? ParallelMode { get; private set; }
    public Guid? MatchingParallelStepId { get; private set; }
    protected WorkflowStep() { }
    public WorkflowStep(Guid id, ICurrentTenant tenant, Guid definitionId, string code, string titleKey, DefinitionStepType stepType, int sequence,
        bool isMandatory, bool allowReassignment, bool isActive, string descriptionKey = null, decimal? estimatedDuration = null,
        DefinitionDurationUnit? durationUnit = null, DefinitionParallelMode? parallelMode = null, Guid? matchingParallelStepId = null, Guid? slaPolicyId = null) : base(CatalogueScope.Id(id))
    {
        (TenantId, TenantScopeId) = CatalogueScope.From(tenant); DefinitionId = CatalogueScope.Id(definitionId);
        Code = CatalogueScope.Key(code, 128); TitleKey = CatalogueScope.Key(titleKey, 256);
        DescriptionKey = descriptionKey == null ? null : CatalogueScope.Key(descriptionKey, 256);
        StepType = stepType; Sequence = sequence; IsMandatory = isMandatory; AllowReassignment = allowReassignment; IsActive = isActive;
        EstimatedDuration = estimatedDuration; DurationUnit = durationUnit; ParallelMode = parallelMode; MatchingParallelStepId = matchingParallelStepId;
        if (slaPolicyId == Guid.Empty) throw new ArgumentException("Invalid SLA policy ID.", nameof(slaPolicyId));
        SlaPolicyId = slaPolicyId;
    }
}

public class WorkflowTransition : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public Guid DefinitionId { get; private set; }
    public string Code { get; private set; }
    public Guid FromStepId { get; private set; }
    public Guid ToStepId { get; private set; }
    public string TransitionNameKey { get; private set; }
    public string ActionCode { get; private set; }
    public Guid? ConditionSetId { get; private set; }
    public int Priority { get; private set; }
    public bool IsDefault { get; private set; }
    protected WorkflowTransition() { }
    public WorkflowTransition(Guid id, ICurrentTenant tenant, Guid definitionId, string code, Guid fromStepId, Guid toStepId, string actionCode, int priority,
        bool isDefault, Guid? conditionSetId = null, string transitionNameKey = null) : base(CatalogueScope.Id(id))
    {
        (TenantId, TenantScopeId) = CatalogueScope.From(tenant); DefinitionId = CatalogueScope.Id(definitionId); Code = CatalogueScope.Key(code, 128);
        FromStepId = CatalogueScope.Id(fromStepId); ToStepId = CatalogueScope.Id(toStepId); ActionCode = CatalogueScope.Key(actionCode, 64);
        Priority = priority; IsDefault = isDefault; ConditionSetId = conditionSetId;
        TransitionNameKey = transitionNameKey == null ? null : CatalogueScope.Key(transitionNameKey, 256);
    }
}

public class WorkflowStepRole : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public Guid DefinitionId { get; private set; }
    public Guid StepId { get; private set; }
    public Guid RoleId { get; private set; }
    public bool IsRequired { get; private set; }
    public StepAssignmentMode AssignmentMode { get; private set; }
    public StepOrganizationScopeMode OrganizationScopeMode { get; private set; }
    protected WorkflowStepRole() { }
    public WorkflowStepRole(Guid id, ICurrentTenant tenant, Guid definitionId, Guid stepId, Guid roleId, bool isRequired,
        StepAssignmentMode assignmentMode, StepOrganizationScopeMode organizationScopeMode) : base(CatalogueScope.Id(id))
    {
        (TenantId, TenantScopeId) = CatalogueScope.From(tenant); DefinitionId = CatalogueScope.Id(definitionId); StepId = CatalogueScope.Id(stepId);
        RoleId = CatalogueScope.Id(roleId); IsRequired = isRequired; AssignmentMode = assignmentMode; OrganizationScopeMode = organizationScopeMode;
    }
}

// This slice supports definition-owned conditions only. SLA ownership requires the later SLA schema.
public class ConditionSet : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public Guid DefinitionId { get; private set; }
    public string Code { get; private set; }
    protected ConditionSet() { }
    public ConditionSet(Guid id, ICurrentTenant tenant, Guid definitionId, string code) : base(CatalogueScope.Id(id))
    { (TenantId, TenantScopeId) = CatalogueScope.From(tenant); DefinitionId = CatalogueScope.Id(definitionId); Code = CatalogueScope.Key(code, 128); }
}

public class ConditionNode : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public Guid ConditionSetId { get; private set; }
    public Guid? ParentNodeId { get; private set; }
    public int SortOrder { get; private set; }
    public ConditionNodeType NodeType { get; private set; }
    public string FieldCode { get; private set; }
    public ConditionOperator? Operator { get; private set; }
    public ConditionValueType? ValueType { get; private set; }
    public string TextValue { get; private set; }
    public decimal? DecimalValue { get; private set; }
    public bool? BooleanValue { get; private set; }
    public DateOnly? DateValue { get; private set; }
    public DateTime? DateTimeValue { get; private set; }
    protected ConditionNode() { }
    public ConditionNode(Guid id, ICurrentTenant tenant, Guid conditionSetId, Guid? parentNodeId, int sortOrder, ConditionNodeType nodeType,
        string fieldCode = null, ConditionOperator? @operator = null, ConditionValueType? valueType = null, string textValue = null,
        decimal? decimalValue = null, bool? booleanValue = null, DateOnly? dateValue = null, DateTime? dateTimeValue = null) : base(CatalogueScope.Id(id))
    {
        (TenantId, TenantScopeId) = CatalogueScope.From(tenant); ConditionSetId = CatalogueScope.Id(conditionSetId); ParentNodeId = parentNodeId;
        SortOrder = sortOrder; NodeType = nodeType; FieldCode = fieldCode == null ? null : CatalogueScope.Key(fieldCode, 128);
        Operator = @operator; ValueType = valueType; TextValue = textValue; DecimalValue = decimalValue; BooleanValue = booleanValue;
        DateValue = dateValue; DateTimeValue = dateTimeValue;
    }
}