using System;
using System.Collections.Generic;
using System.Linq;

namespace ResourceryPlatformWorkflow.Workflow.WorkflowDefinitions;

/// <summary>
/// Checks a caller-supplied, complete graph. This does not load or lock data, authorize a
/// caller, validate external references, or make the graph safe to publish.
/// </summary>
public static class WorkflowDefinitionGraphValidator
{
    public static IReadOnlyList<string> Validate(
        WorkflowDefinition definition,
        IReadOnlyCollection<WorkflowStep> steps,
        IReadOnlyCollection<WorkflowTransition> transitions,
        IReadOnlyCollection<WorkflowStepRole> roles,
        IReadOnlyCollection<ConditionSet> conditionSets,
        IReadOnlyCollection<ConditionNode> conditionNodes)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(transitions);
        ArgumentNullException.ThrowIfNull(roles);
        ArgumentNullException.ThrowIfNull(conditionSets);
        ArgumentNullException.ThrowIfNull(conditionNodes);

        var errors = new List<string>();
        var scope = definition.TenantScopeId;
        if (steps.Any(x => x == null) || transitions.Any(x => x == null) || roles.Any(x => x == null) ||
            conditionSets.Any(x => x == null) || conditionNodes.Any(x => x == null))
        {
            errors.Add("Graph collections must not contain null entries.");
            return errors;
        }

        if (steps.Any(x => x.TenantScopeId != scope || x.TenantId != definition.TenantId || x.DefinitionId != definition.Id || x.IsDeleted) ||
            transitions.Any(x => x.TenantScopeId != scope || x.TenantId != definition.TenantId || x.DefinitionId != definition.Id || x.IsDeleted) ||
            roles.Any(x => x.TenantScopeId != scope || x.TenantId != definition.TenantId || x.DefinitionId != definition.Id || x.IsDeleted) ||
            conditionSets.Any(x => x.TenantScopeId != scope || x.TenantId != definition.TenantId || x.DefinitionId != definition.Id || x.IsDeleted) ||
            conditionNodes.Any(x => x.TenantScopeId != scope || x.TenantId != definition.TenantId || x.IsDeleted))
            errors.Add("Graph contains deleted or incorrectly scoped records.");

        if (definition.IsDeleted || definition.Id == Guid.Empty ||
            (definition.TenantId.HasValue ? definition.TenantId == Guid.Empty || definition.TenantId != scope : scope != Guid.Empty))
            errors.Add("Definition has an invalid tenant scope or is deleted.");

        if (definition.Version <= 0 || definition.ServiceId == Guid.Empty || string.IsNullOrWhiteSpace(definition.Code))
            errors.Add("Definition identity or version is invalid.");

        if (steps.GroupBy(x => x.Id).Any(x => x.Key == Guid.Empty || x.Count() != 1) ||
            transitions.GroupBy(x => x.Id).Any(x => x.Key == Guid.Empty || x.Count() != 1) ||
            roles.GroupBy(x => x.Id).Any(x => x.Key == Guid.Empty || x.Count() != 1) ||
            conditionSets.GroupBy(x => x.Id).Any(x => x.Key == Guid.Empty || x.Count() != 1) ||
            conditionNodes.GroupBy(x => x.Id).Any(x => x.Key == Guid.Empty || x.Count() != 1))
            errors.Add("Graph contains empty or duplicate record IDs.");

        var stepById = steps.GroupBy(x => x.Id).ToDictionary(x => x.Key, x => x.First());
        var setIds = conditionSets.Select(x => x.Id).ToHashSet();
        if (steps.GroupBy(x => x.Code, StringComparer.Ordinal).Any(x => string.IsNullOrWhiteSpace(x.Key) || x.Count() > 1) ||
            transitions.GroupBy(x => x.Code, StringComparer.Ordinal).Any(x => string.IsNullOrWhiteSpace(x.Key) || x.Count() > 1) ||
            conditionSets.GroupBy(x => x.Code, StringComparer.Ordinal).Any(x => string.IsNullOrWhiteSpace(x.Key) || x.Count() > 1))
            errors.Add("Graph codes must be nonempty and unique within their record type.");

        var starts = steps.Where(x => x.StepType == DefinitionStepType.Start).ToArray();
        var ends = steps.Where(x => x.StepType == DefinitionStepType.End).ToArray();
        if (starts.Length != 1 || ends.Length == 0)
            errors.Add("Graph must contain exactly one start and at least one end.");
        if (steps.Any(x => !Enum.IsDefined(x.StepType) || x.Sequence <= 0 || !x.IsActive))
            errors.Add("Every step must be active and have a valid type and positive sequence.");

        foreach (var step in steps)
        {
            if (step.ParallelMode.HasValue && !Enum.IsDefined(step.ParallelMode.Value) ||
                step.DurationUnit.HasValue && !Enum.IsDefined(step.DurationUnit.Value) ||
                step.EstimatedDuration.HasValue != step.DurationUnit.HasValue || step.EstimatedDuration < 0 ||
                (step.StepType != DefinitionStepType.Parallel && (step.ParallelMode.HasValue || step.MatchingParallelStepId.HasValue)))
                errors.Add($"Step {step.Id} has invalid duration or parallel settings.");
            if (step.MatchingParallelStepId.HasValue &&
                (!stepById.TryGetValue(step.MatchingParallelStepId.Value, out var match) || match.Id == step.Id ||
                 match.StepType != DefinitionStepType.Parallel || !step.ParallelMode.HasValue || !match.ParallelMode.HasValue ||
                 step.ParallelMode == match.ParallelMode || match.MatchingParallelStepId != step.Id))
                errors.Add($"Step {step.Id} has an invalid parallel match.");
        }

        foreach (var transition in transitions)
        {
            if (!stepById.ContainsKey(transition.FromStepId) || !stepById.ContainsKey(transition.ToStepId) ||
                (transition.ConditionSetId.HasValue && !setIds.Contains(transition.ConditionSetId.Value)) ||
                string.IsNullOrWhiteSpace(transition.ActionCode) || transition.Priority <= 0)
                errors.Add($"Transition {transition.Id} has invalid endpoints, condition, action, or priority.");
            if (stepById.TryGetValue(transition.FromStepId, out var from) && from.StepType == DefinitionStepType.End ||
                stepById.TryGetValue(transition.ToStepId, out var to) && to.StepType == DefinitionStepType.Start)
                errors.Add($"Transition {transition.Id} enters a start or leaves an end.");
        }
        if (transitions.GroupBy(x => (x.FromStepId, x.ActionCode, x.Priority)).Any(x => x.Count() > 1) ||
            transitions.Where(x => x.IsDefault).GroupBy(x => (x.FromStepId, x.ActionCode)).Any(x => x.Count() > 1))
            errors.Add("Transitions contain duplicate priorities or default branches for an action.");

        if (starts.Length == 1 && ends.Length > 0)
        {
            var forward = Reach(starts.Select(x => x.Id), transitions.Select(x => (x.FromStepId, x.ToStepId)));
            var backward = Reach(ends.Select(x => x.Id), transitions.Select(x => (x.ToStepId, x.FromStepId)));
            if (steps.Any(x => !forward.Contains(x.Id) || !backward.Contains(x.Id)))
                errors.Add("Every step must be reachable from the start and able to reach an end.");
        }

        if (roles.Any(x => !stepById.ContainsKey(x.StepId) || x.RoleId == Guid.Empty ||
                           !Enum.IsDefined(x.AssignmentMode) || !Enum.IsDefined(x.OrganizationScopeMode)) ||
            roles.GroupBy(x => (x.StepId, x.RoleId)).Any(x => x.Count() > 1))
            errors.Add("Role assignments contain an invalid step, role, mode, or duplicate.");

        if (conditionNodes.Any(x => !setIds.Contains(x.ConditionSetId)))
            errors.Add("A condition node references an unknown set.");
        foreach (var set in conditionSets)
            ValidateConditionSet(set, conditionNodes.Where(x => x.ConditionSetId == set.Id).ToArray(), errors);

        return errors;
    }

    private static HashSet<Guid> Reach(IEnumerable<Guid> roots, IEnumerable<(Guid From, Guid To)> edges)
    {
        var outgoing = edges.ToLookup(x => x.From, x => x.To);
        var visited = new HashSet<Guid>();
        var pending = new Stack<Guid>(roots);
        while (pending.TryPop(out var id))
            if (visited.Add(id))
                foreach (var next in outgoing[id]) pending.Push(next);
        return visited;
    }

    private static void ValidateConditionSet(ConditionSet set, ConditionNode[] nodes, List<string> errors)
    {
        var byId = nodes.GroupBy(x => x.Id).ToDictionary(x => x.Key, x => x.First());
        var roots = nodes.Where(x => !x.ParentNodeId.HasValue).ToArray();
        var children = nodes.Where(x => x.ParentNodeId.HasValue).ToLookup(x => x.ParentNodeId.Value);
        if (roots.Length != 1 || nodes.Any(x => x.ParentNodeId.HasValue && !byId.ContainsKey(x.ParentNodeId.Value)) ||
            nodes.GroupBy(x => (x.ParentNodeId, x.SortOrder)).Any(x => x.Key.SortOrder <= 0 || x.Count() > 1) ||
            roots.Length == 1 && Reach(new[] { roots[0].Id }, nodes.Where(x => x.ParentNodeId.HasValue).Select(x => (x.ParentNodeId.Value, x.Id))).Count != nodes.Length)
            errors.Add($"Condition set {set.Id} is not a single ordered tree.");

        foreach (var node in nodes)
        {
            var childCount = children[node.Id].Count();
            var valueCount = (node.TextValue != null ? 1 : 0) + (node.DecimalValue.HasValue ? 1 : 0) +
                             (node.BooleanValue.HasValue ? 1 : 0) + (node.DateValue.HasValue ? 1 : 0) + (node.DateTimeValue.HasValue ? 1 : 0);
            var valid = Enum.IsDefined(node.NodeType);
            if (node.NodeType == ConditionNodeType.Predicate)
            {
                valid &= childCount == 0 && !string.IsNullOrWhiteSpace(node.FieldCode) && node.Operator.HasValue && Enum.IsDefined(node.Operator.Value);
                if (node.Operator is ConditionOperator.IsNull or ConditionOperator.IsNotNull)
                    valid &= !node.ValueType.HasValue && valueCount == 0;
                else
                    valid &= node.ValueType.HasValue && Enum.IsDefined(node.ValueType.Value) && valueCount == 1 && (node.ValueType switch
                    {
                        ConditionValueType.Boolean => node.BooleanValue.HasValue,
                        ConditionValueType.Decimal => node.DecimalValue.HasValue,
                        ConditionValueType.Text or ConditionValueType.Choice => node.TextValue != null,
                        ConditionValueType.Date => node.DateValue.HasValue,
                        ConditionValueType.DateTime => node.DateTimeValue.HasValue,
                        _ => false
                    });
            }
            else
            {
                valid &= node.FieldCode == null && !node.Operator.HasValue && !node.ValueType.HasValue && valueCount == 0;
                valid &= node.NodeType == ConditionNodeType.Not ? childCount == 1 : childCount >= 2;
            }
            if (!valid) errors.Add($"Condition node {node.Id} has an invalid shape or child count.");
        }
    }
}