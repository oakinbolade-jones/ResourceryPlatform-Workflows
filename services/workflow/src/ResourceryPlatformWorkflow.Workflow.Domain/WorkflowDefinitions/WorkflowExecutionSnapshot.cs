using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace ResourceryPlatformWorkflow.Workflow.WorkflowDefinitions;

/// <summary>A detached, immutable copy of the executable subset of a complete definition graph.</summary>
public sealed class WorkflowExecutionSnapshot
{
    internal sealed record Step(Guid Id, string Code, DefinitionStepType Type);
    internal sealed record Transition(Guid Id, Guid From, Guid To, string Action, int Priority, bool Default, Guid? SetId);
    internal sealed record Node(Guid Id, Guid? ParentId, int Order, ConditionNodeType Type, string Field,
        ConditionOperator? Operator, ConditionValueType? ValueType, object Value);
    internal sealed record Role(Guid Id, Guid RoleId);

    internal IReadOnlyDictionary<Guid, Step> Steps { get; }
    internal IReadOnlyList<Transition> Transitions { get; }
    internal IReadOnlyDictionary<Guid, Role> Roles { get; }
    internal IReadOnlyDictionary<Guid, IReadOnlyList<Node>> Conditions { get; }
    internal Guid StartId { get; }
    public Guid DefinitionId { get; }
    public Guid TenantScopeId { get; }
    public Guid? ServiceId { get; }
    public string Code { get; }
    public int Version { get; }

    private WorkflowExecutionSnapshot(WorkflowDefinition definition, WorkflowStep[] steps, WorkflowTransition[] transitions,
        WorkflowStepRole[] roles, ConditionSet[] sets, ConditionNode[] nodes)
    {
        DefinitionId = definition.Id; TenantScopeId = definition.TenantScopeId; ServiceId = definition.ServiceId;
        Code = definition.Code; Version = definition.Version;
        Steps = new ReadOnlyDictionary<Guid, Step>(steps.ToDictionary(x => x.Id, x => new Step(x.Id, x.Code, x.StepType)));
        StartId = steps.Single(x => x.StepType == DefinitionStepType.Start).Id;
        Transitions = Array.AsReadOnly(transitions.Select(x => new Transition(x.Id, x.FromStepId, x.ToStepId, x.ActionCode,
            x.Priority, x.IsDefault, x.ConditionSetId)).ToArray());
        Roles = new ReadOnlyDictionary<Guid, Role>(roles.ToDictionary(x => x.StepId, x => new Role(x.Id, x.RoleId)));
        Conditions = new ReadOnlyDictionary<Guid, IReadOnlyList<Node>>(sets.ToDictionary(x => x.Id, x =>
            (IReadOnlyList<Node>)Array.AsReadOnly(nodes.Where(n => n.ConditionSetId == x.Id).Select(n =>
                new Node(n.Id, n.ParentNodeId, n.SortOrder, n.NodeType, n.FieldCode, n.Operator, n.ValueType,
                    n.ValueType switch
                    {
                        ConditionValueType.Boolean => n.BooleanValue,
                        ConditionValueType.Decimal => n.DecimalValue,
                        ConditionValueType.Text or ConditionValueType.Choice => n.TextValue,
                        ConditionValueType.Date => n.DateValue,
                        ConditionValueType.DateTime => n.DateTimeValue,
                        _ => null
                    })).ToArray())));
    }

    public static WorkflowExecutionSnapshot Create(WorkflowDefinition definition, IReadOnlyCollection<WorkflowStep> steps,
        IReadOnlyCollection<WorkflowTransition> transitions, IReadOnlyCollection<WorkflowStepRole> roles,
        IReadOnlyCollection<ConditionSet> conditionSets, IReadOnlyCollection<ConditionNode> conditionNodes)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(steps); ArgumentNullException.ThrowIfNull(transitions);
        ArgumentNullException.ThrowIfNull(roles); ArgumentNullException.ThrowIfNull(conditionSets); ArgumentNullException.ThrowIfNull(conditionNodes);
        // The caller must supply a stable, complete graph; this copy cannot protect against concurrent writers.
        var ss = steps.ToArray(); var ts = transitions.ToArray(); var rs = roles.ToArray();
        var sets = conditionSets.ToArray(); var nodes = conditionNodes.ToArray();
        var errors = WorkflowDefinitionGraphValidator.Validate(definition, ss, ts, rs, sets, nodes).ToList();
        if (ss.Any(x => x == null) || ts.Any(x => x == null) || rs.Any(x => x == null) || sets.Any(x => x == null) || nodes.Any(x => x == null))
            throw new ArgumentException(string.Join(" ", errors));
        if (ss.Any(x => x.StepType is DefinitionStepType.Parallel or DefinitionStepType.Notification))
            errors.Add("Parallel and notification steps are not supported.");
        if (rs.Any(x => x.AssignmentMode != StepAssignmentMode.AnyEligible || x.OrganizationScopeMode != StepOrganizationScopeMode.ExactOrganizationUnit))
            errors.Add("Only AnyEligible and ExactOrganizationUnit are supported.");
        if (rs.Any(x => !x.IsRequired) || ss.Any(x => IsHuman(x.StepType) && !x.IsMandatory))
            errors.Add("Optional human steps and optional roles are not supported.");
        foreach (var step in ss)
        {
            var human = IsHuman(step.StepType);
            if (rs.Count(x => x.StepId == step.Id) != (human ? 1 : 0))
                errors.Add($"Step {step.Id} must have exactly one role for a human step and none otherwise.");
            if (step.StepType is DefinitionStepType.Start or DefinitionStepType.Decision &&
                ts.Where(x => x.FromStepId == step.Id).Select(x => x.ActionCode).Distinct(StringComparer.Ordinal).Count() != 1)
                errors.Add($"Automatic step {step.Id} must have exactly one action code.");
            if (human && !ts.Any(x => x.FromStepId == step.Id))
                errors.Add($"Human step {step.Id} must have an outgoing transition.");
        }
        if (ts.Any(x => x.IsDefault && x.ConditionSetId.HasValue))
            errors.Add("Default transitions cannot have conditions.");
        if (nodes.Any(x => x.DecimalValue.HasValue &&
            (x.DecimalValue.Value <= -1000000000000000m || x.DecimalValue.Value >= 1000000000000000m ||
             decimal.Round(x.DecimalValue.Value, 4) != x.DecimalValue.Value)))
            errors.Add("Condition decimal is outside decimal(19,4).");
        if (errors.Count != 0) throw new ArgumentException(string.Join(" ", errors));
        foreach (var set in sets)
        {
            var setNodes = nodes.Where(x => x.ConditionSetId == set.Id).ToArray();
            var children = setNodes.Where(x => x.ParentNodeId.HasValue).ToLookup(x => x.ParentNodeId.Value);
            var pending = new Stack<(ConditionNode Node, int Depth)>();
            pending.Push((setNodes.Single(x => !x.ParentNodeId.HasValue), 1));
            while (pending.TryPop(out var entry))
            {
                if (entry.Depth > 128) throw new ArgumentException("Condition tree exceeds maximum depth of 128 nodes.");
                foreach (var child in children[entry.Node.Id]) pending.Push((child, entry.Depth + 1));
            }
        }
        return new WorkflowExecutionSnapshot(definition, ss, ts, rs, sets, nodes);
    }

    internal static bool IsHuman(DefinitionStepType type) => type is DefinitionStepType.Task or DefinitionStepType.Review
        or DefinitionStepType.Approval or DefinitionStepType.Rejection;
}