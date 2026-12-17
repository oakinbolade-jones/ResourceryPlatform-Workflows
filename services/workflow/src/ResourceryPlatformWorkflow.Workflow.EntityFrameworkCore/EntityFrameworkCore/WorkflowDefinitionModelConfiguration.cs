using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ResourceryPlatformWorkflow.Workflow.Catalogue;
using ResourceryPlatformWorkflow.Workflow.WorkflowDefinitions;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.EntityFrameworkCore.Modeling;
using Volo.Abp.MultiTenancy;

namespace ResourceryPlatformWorkflow.Workflow.EntityFrameworkCore;

internal static class WorkflowDefinitionModelConfiguration
{
    private const string Collation = "Latin1_General_100_BIN2";
    private const string Scope = "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')";

    private static EntityTypeBuilder<T> Entity<T>(ModelBuilder model, string table) where T : FullAuditedAggregateRoot<Guid>, IMultiTenant
    {
        var b = model.Entity<T>();
        b.ToTable(WorkflowDbProperties.DbTablePrefix + table, WorkflowDbProperties.DbSchema, t => t.HasCheckConstraint("CK_" + table + "_Scope", Scope));
        b.ConfigureByConvention(); b.ConfigureMultiTenant();
        b.HasKey("Id"); b.HasAlternateKey("TenantScopeId", "Id");
        return b;
    }
    private static void Check<T>(EntityTypeBuilder<T> b, string table, string name, string sql) where T : class =>
        b.ToTable(WorkflowDbProperties.DbTablePrefix + table, WorkflowDbProperties.DbSchema, t => t.HasCheckConstraint("CK_" + table + "_" + name, sql));
    private static void Key<T>(EntityTypeBuilder<T> b, string property, int length, bool required = true) where T : class =>
        b.Property<string>(property).HasMaxLength(length).UseCollation(Collation).IsRequired(required);
    private static void Resource<T>(EntityTypeBuilder<T> b, string property) where T : class =>
        b.HasOne<LocalizationResource>().WithMany().HasForeignKey("TenantScopeId", property).HasPrincipalKey("TenantScopeId", "ResourceKey").OnDelete(DeleteBehavior.Restrict);
    private static void Definition<T>(EntityTypeBuilder<T> b) where T : class =>
        b.HasOne<WorkflowDefinition>().WithMany().HasForeignKey("TenantScopeId", "DefinitionId").HasPrincipalKey("TenantScopeId", "Id").OnDelete(DeleteBehavior.Restrict);

    public static void ConfigureWorkflowDefinitions(this ModelBuilder model)
    {
        var definition = Entity<WorkflowDefinition>(model, "WfDefinitions");
        Key(definition, nameof(WorkflowDefinition.Code), 128); Key(definition, nameof(WorkflowDefinition.NameKey), 256); Key(definition, nameof(WorkflowDefinition.DescriptionKey), 256, false);
        definition.Property(x => x.Status).HasConversion<short>(); definition.Property(x => x.RowVersion).IsRowVersion().IsRequired();
        definition.Property(x => x.PublishedAt).HasColumnType("datetime2(7)");
        definition.HasOne<CatalogService>().WithMany().HasForeignKey(x => new { x.TenantScopeId, x.ServiceId }).HasPrincipalKey(x => new { x.TenantScopeId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        Resource(definition, nameof(WorkflowDefinition.NameKey)); Resource(definition, nameof(WorkflowDefinition.DescriptionKey));
        definition.HasIndex(x => new { x.TenantScopeId, x.Code, x.Version }).IsUnique().HasDatabaseName("UX_WfDefinitions_Identity");
        definition.HasIndex(x => new { x.TenantScopeId, x.ServiceId, x.Status, x.IsActive, x.Code, x.Version }).HasDatabaseName("IX_WfDefinitions_ServiceStatus");
        Check(definition, "WfDefinitions", "Values", "LEN(LTRIM(RTRIM([Code]))) > 0 AND [Version] > 0 AND [Status] IN (0,1)");

        var step = Entity<WorkflowStep>(model, "WfSteps");
        Key(step, nameof(WorkflowStep.Code), 128); Key(step, nameof(WorkflowStep.TitleKey), 256); Key(step, nameof(WorkflowStep.DescriptionKey), 256, false);
        step.Property(x => x.StepType).HasConversion<short>(); step.Property(x => x.DurationUnit).HasConversion<short>(); step.Property(x => x.ParallelMode).HasConversion<short>();
        step.Property(x => x.EstimatedDuration).HasPrecision(19, 4);
        step.HasAlternateKey(x => new { x.TenantScopeId, x.DefinitionId, x.Id });
        Definition(step); Resource(step, nameof(WorkflowStep.TitleKey)); Resource(step, nameof(WorkflowStep.DescriptionKey));
        step.HasOne<WorkflowStep>().WithMany().HasForeignKey(x => new { x.TenantScopeId, x.DefinitionId, x.MatchingParallelStepId }).HasPrincipalKey(x => new { x.TenantScopeId, x.DefinitionId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        step.HasIndex(x => new { x.TenantScopeId, x.DefinitionId, x.Code }).IsUnique().HasDatabaseName("UX_WfSteps_Code");
        step.HasIndex(x => new { x.TenantScopeId, x.DefinitionId, x.Sequence }).HasDatabaseName("IX_WfSteps_Sequence");
        Check(step, "WfSteps", "Values", "LEN(LTRIM(RTRIM([Code]))) > 0 AND [Sequence] > 0 AND [StepType] IN (0,1,2,3,4,5,6,7,8) AND ([DurationUnit] IS NULL OR [DurationUnit] IN (0,1,2,3)) AND (([EstimatedDuration] IS NULL AND [DurationUnit] IS NULL) OR ([EstimatedDuration] IS NOT NULL AND [EstimatedDuration] >= 0 AND [DurationUnit] IS NOT NULL)) AND ([ParallelMode] IS NULL OR [ParallelMode] IN (0,1)) AND ([StepType] = 7 OR ([ParallelMode] IS NULL AND [MatchingParallelStepId] IS NULL))");

        var set = Entity<ConditionSet>(model, "WfConditionSets");
        Key(set, nameof(ConditionSet.Code), 128); Definition(set);
        set.HasAlternateKey(x => new { x.TenantScopeId, x.DefinitionId, x.Id });
        set.HasIndex(x => new { x.TenantScopeId, x.DefinitionId, x.Code }).IsUnique().HasDatabaseName("UX_WfConditionSets_Code");
        Check(set, "WfConditionSets", "Code", "LEN(LTRIM(RTRIM([Code]))) > 0");

        var transition = Entity<WorkflowTransition>(model, "WfTransitions");
        Key(transition, nameof(WorkflowTransition.Code), 128); Key(transition, nameof(WorkflowTransition.ActionCode), 64); Key(transition, nameof(WorkflowTransition.TransitionNameKey), 256, false);
        transition.HasAlternateKey(x => new { x.TenantScopeId, x.DefinitionId, x.Id });
        Definition(transition); Resource(transition, nameof(WorkflowTransition.TransitionNameKey));
        transition.HasOne<WorkflowStep>().WithMany().HasForeignKey(x => new { x.TenantScopeId, x.DefinitionId, x.FromStepId }).HasPrincipalKey(x => new { x.TenantScopeId, x.DefinitionId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        transition.HasOne<WorkflowStep>().WithMany().HasForeignKey(x => new { x.TenantScopeId, x.DefinitionId, x.ToStepId }).HasPrincipalKey(x => new { x.TenantScopeId, x.DefinitionId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        transition.HasOne<ConditionSet>().WithMany().HasForeignKey(x => new { x.TenantScopeId, x.DefinitionId, x.ConditionSetId }).HasPrincipalKey(x => new { x.TenantScopeId, x.DefinitionId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        transition.HasIndex(x => new { x.TenantScopeId, x.DefinitionId, x.Code }).IsUnique().HasDatabaseName("UX_WfTransitions_Code");
        transition.HasIndex(x => new { x.TenantScopeId, x.DefinitionId, x.FromStepId, x.ActionCode, x.Priority }).IsUnique().HasDatabaseName("UX_WfTransitions_Priority");
        transition.HasIndex(x => new { x.TenantScopeId, x.DefinitionId, x.FromStepId, x.ActionCode }).IsUnique().HasFilter("[IsDefault] = 1 AND [IsDeleted] = 0").HasDatabaseName("UX_WfTransitions_Default");
        transition.HasIndex(x => new { x.TenantScopeId, x.DefinitionId, x.ToStepId }).HasDatabaseName("IX_WfTransitions_ToStep");
        Check(transition, "WfTransitions", "Values", "LEN(LTRIM(RTRIM([Code]))) > 0 AND LEN(LTRIM(RTRIM([ActionCode]))) > 0 AND [Priority] > 0");

        var role = Entity<WorkflowStepRole>(model, "WfStepRoles");
        role.Property(x => x.AssignmentMode).HasConversion<short>(); role.Property(x => x.OrganizationScopeMode).HasConversion<short>();
        role.HasOne<WorkflowStep>().WithMany().HasForeignKey(x => new { x.TenantScopeId, x.DefinitionId, x.StepId }).HasPrincipalKey(x => new { x.TenantScopeId, x.DefinitionId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        role.HasIndex(x => new { x.TenantScopeId, x.StepId, x.RoleId }).IsUnique().HasDatabaseName("UX_WfStepRoles_StepRole");
        role.HasIndex(x => new { x.TenantScopeId, x.RoleId, x.StepId }).HasDatabaseName("IX_WfStepRoles_Role");
        Check(role, "WfStepRoles", "Values", "[RoleId] <> '00000000-0000-0000-0000-000000000000' AND [AssignmentMode] IN (0,1,2,3,4) AND [OrganizationScopeMode] IN (0)");

        var node = Entity<ConditionNode>(model, "WfConditionNodes");
        Key(node, nameof(ConditionNode.FieldCode), 128, false); node.Property(x => x.TextValue).HasMaxLength(1024);
        node.Property(x => x.NodeType).HasConversion<short>(); node.Property(x => x.Operator).HasConversion<short>(); node.Property(x => x.ValueType).HasConversion<short>();
        node.Property(x => x.DecimalValue).HasPrecision(19, 4); node.Property(x => x.DateValue).HasColumnType("date"); node.Property(x => x.DateTimeValue).HasColumnType("datetime2(7)");
        node.HasAlternateKey(x => new { x.TenantScopeId, x.ConditionSetId, x.Id });
        node.HasOne<ConditionSet>().WithMany().HasForeignKey(x => new { x.TenantScopeId, x.ConditionSetId }).HasPrincipalKey(x => new { x.TenantScopeId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        node.HasOne<ConditionNode>().WithMany().HasForeignKey(x => new { x.TenantScopeId, x.ConditionSetId, x.ParentNodeId }).HasPrincipalKey(x => new { x.TenantScopeId, x.ConditionSetId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        node.HasIndex(x => new { x.TenantScopeId, x.ConditionSetId, x.ParentNodeId, x.SortOrder }).IsUnique().HasFilter(null).HasDatabaseName("UX_WfConditionNodes_Order");
        Check(node, "WfConditionNodes", "Values", "[SortOrder] > 0 AND [NodeType] IN (0,1,2,3) AND ([Operator] IS NULL OR [Operator] IN (0,1,2,3,4,5,6,7)) AND ([ValueType] IS NULL OR [ValueType] IN (0,1,2,3,4,5))");
        Check(node, "WfConditionNodes", "Shape", "([NodeType] IN (0,1,2) AND [FieldCode] IS NULL AND [Operator] IS NULL AND [ValueType] IS NULL AND [TextValue] IS NULL AND [DecimalValue] IS NULL AND [BooleanValue] IS NULL AND [DateValue] IS NULL AND [DateTimeValue] IS NULL) OR ([NodeType] = 3 AND [FieldCode] IS NOT NULL AND LEN(LTRIM(RTRIM([FieldCode]))) > 0 AND [Operator] IS NOT NULL AND (([Operator] IN (6,7) AND [ValueType] IS NULL AND [TextValue] IS NULL AND [DecimalValue] IS NULL AND [BooleanValue] IS NULL AND [DateValue] IS NULL AND [DateTimeValue] IS NULL) OR ([Operator] IN (0,1,2,3,4,5) AND [ValueType] IS NOT NULL AND (([ValueType] IN (2,5) AND [TextValue] IS NOT NULL AND [DecimalValue] IS NULL AND [BooleanValue] IS NULL AND [DateValue] IS NULL AND [DateTimeValue] IS NULL) OR ([ValueType] = 1 AND [TextValue] IS NULL AND [DecimalValue] IS NOT NULL AND [BooleanValue] IS NULL AND [DateValue] IS NULL AND [DateTimeValue] IS NULL) OR ([ValueType] = 0 AND [TextValue] IS NULL AND [DecimalValue] IS NULL AND [BooleanValue] IS NOT NULL AND [DateValue] IS NULL AND [DateTimeValue] IS NULL) OR ([ValueType] = 3 AND [TextValue] IS NULL AND [DecimalValue] IS NULL AND [BooleanValue] IS NULL AND [DateValue] IS NOT NULL AND [DateTimeValue] IS NULL) OR ([ValueType] = 4 AND [TextValue] IS NULL AND [DecimalValue] IS NULL AND [BooleanValue] IS NULL AND [DateValue] IS NULL AND [DateTimeValue] IS NOT NULL)))))");
    }
}