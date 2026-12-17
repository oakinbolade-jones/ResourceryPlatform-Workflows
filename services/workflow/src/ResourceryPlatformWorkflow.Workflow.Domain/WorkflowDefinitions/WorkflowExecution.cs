using System;
using System.Collections.Generic;
using System.Linq;

namespace ResourceryPlatformWorkflow.Workflow.WorkflowDefinitions;

public enum WorkflowExecutionStatus { Active, Completed }

public sealed record WorkflowExecutionTask(long Id, Guid StepId, string StepCode, Guid EligibleRoleId);
public sealed record WorkflowExecutionHistory(Guid? TransitionId, Guid? FromStepId, Guid ToStepId,
    string Action, Guid ActorId, DateTime OccurredAtUtc, string Comment);

/// <summary>
/// An assertion from a trusted authorization boundary, not a credential and not safe to bind to client input.
/// Roles must already be eligible for this instance, task, action and exact organization scope.
/// </summary>
public sealed class WorkflowAuthorizedActor
{
    private readonly HashSet<Guid> _roles;
    public Guid ActorId { get; }
    public Guid TenantScopeId { get; }
    public Guid InstanceId { get; }
    public long TaskId { get; }
    public long Revision { get; }
    public string Action { get; }

    public WorkflowAuthorizedActor(Guid actorId, Guid tenantScopeId, Guid instanceId, long taskId, long revision,
        string action, IEnumerable<Guid> eligibleRoles)
    {
        if (actorId == Guid.Empty || instanceId == Guid.Empty || taskId <= 0 || revision < 0 || string.IsNullOrWhiteSpace(action))
            throw new ArgumentException("Invalid authorization assertion.");
        ArgumentNullException.ThrowIfNull(eligibleRoles);
        ActorId = actorId; TenantScopeId = tenantScopeId; InstanceId = instanceId; TaskId = taskId; Revision = revision; Action = action;
        _roles = new HashSet<Guid>(eligibleRoles);
        if (_roles.Contains(Guid.Empty)) throw new ArgumentException("Invalid eligible role.", nameof(eligibleRoles));
    }

    internal bool HasRole(Guid role) => _roles.Contains(role);
}

/// <summary>Isolated in-memory execution; persistence, authentication and authorization are caller responsibilities.</summary>
public sealed class WorkflowExecution
{
    private readonly object _gate = new();
    private readonly WorkflowExecutionSnapshot _definition;
    private readonly List<WorkflowExecutionHistory> _history = new();
    private WorkflowExecutionTask _task;
    private Guid _currentStepId;
    private long _nextTaskId = 1;
    private long _revision;
    private DateTime _lastTime;
    public Guid Id { get; }
    public WorkflowExecutionSnapshot Definition => _definition;

    private WorkflowExecution(Guid id, WorkflowExecutionSnapshot definition) { Id = id; _definition = definition; }

    public static WorkflowExecution Start(Guid id, WorkflowExecutionSnapshot definition, Guid actorId, DateTime occurredAtUtc,
        IReadOnlyDictionary<string, object> values)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (id == Guid.Empty || actorId == Guid.Empty) throw new ArgumentException("Instance and actor IDs are required.");
        CheckTime(occurredAtUtc);
        var context = CopyValues(values);
        var instance = new WorkflowExecution(id, definition);
        var history = new List<WorkflowExecutionHistory>
        {
            new(null, null, definition.StartId, null, actorId, occurredAtUtc, null)
        };
        var destination = instance.Route(definition.StartId, null, context, actorId, occurredAtUtc, null, history);
        instance.Commit(destination, history, occurredAtUtc);
        return instance;
    }

    public WorkflowExecutionView GetView()
    {
        lock (_gate)
            return new WorkflowExecutionView(Id, _definition.DefinitionId, _definition.Version, _definition.TenantScopeId,
                _revision, _currentStepId, _task == null ? WorkflowExecutionStatus.Completed : WorkflowExecutionStatus.Active,
                _task, Array.AsReadOnly(_history.ToArray()));
    }

    public void Act(WorkflowAuthorizedActor actor, string action, IReadOnlyDictionary<string, object> values,
        DateTime occurredAtUtc, string comment = null)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (string.IsNullOrWhiteSpace(action)) throw new ArgumentException("Action is required.", nameof(action));
        CheckTime(occurredAtUtc);
        var context = CopyValues(values);
        lock (_gate)
        {
            if (_task == null) throw new InvalidOperationException("Execution is complete.");
            if (actor.ActorId == Guid.Empty || actor.TenantScopeId != _definition.TenantScopeId || actor.InstanceId != Id ||
                actor.TaskId != _task.Id || actor.Revision != _revision || !string.Equals(actor.Action, action, StringComparison.Ordinal) ||
                !actor.HasRole(_task.EligibleRoleId))
                throw new UnauthorizedAccessException("Authorization assertion does not match the current task and action.");
            if (occurredAtUtc < _lastTime) throw new ArgumentException("Time cannot precede the previous event.", nameof(occurredAtUtc));
            var history = new List<WorkflowExecutionHistory>();
            // Route completely before changing the current task, revision, or history.
            var destination = Route(_currentStepId, action, context, actor.ActorId, occurredAtUtc, comment, history);
            Commit(destination, history, occurredAtUtc);
            _revision++;
        }
    }

    private Guid Route(Guid from, string action, IReadOnlyDictionary<string, object> values, Guid actor,
        DateTime time, string comment, List<WorkflowExecutionHistory> history)
    {
        var visited = new HashSet<Guid>();
        while (true)
        {
            var step = _definition.Steps[from];
            if (action == null)
            {
                if (!visited.Add(from)) throw new InvalidOperationException("Automatic routing cycle detected.");
                action = _definition.Transitions.First(x => x.From == from).Action;
            }
            var choices = _definition.Transitions.Where(x => x.From == from && string.Equals(x.Action, action, StringComparison.Ordinal)).ToArray();
            var selected = choices.Where(x => !x.Default).OrderBy(x => x.Priority)
                .FirstOrDefault(x => !x.SetId.HasValue || Evaluate(x.SetId.Value, values))
                ?? choices.SingleOrDefault(x => x.Default);
            if (selected == null) throw new InvalidOperationException("No transition matches the action and conditions.");
            history.Add(new WorkflowExecutionHistory(selected.Id, from, selected.To, action, actor, time, comment));
            from = selected.To;
            step = _definition.Steps[from];
            if (step.Type == DefinitionStepType.End || WorkflowExecutionSnapshot.IsHuman(step.Type)) return from;
            action = null;
            comment = null;
        }
    }

    private void Commit(Guid destination, List<WorkflowExecutionHistory> history, DateTime time)
    {
        var step = _definition.Steps[destination];
        var task = WorkflowExecutionSnapshot.IsHuman(step.Type)
            ? new WorkflowExecutionTask(_nextTaskId, step.Id, step.Code, _definition.Roles[step.Id].RoleId) : null;
        _history.AddRange(history);
        _currentStepId = destination; _task = task; _lastTime = time;
        if (task != null) _nextTaskId++;
    }

    private bool Evaluate(Guid setId, IReadOnlyDictionary<string, object> values)
    {
        var nodes = _definition.Conditions[setId];
        bool Visit(WorkflowExecutionSnapshot.Node node)
        {
            var children = nodes.Where(x => x.ParentId == node.Id).OrderBy(x => x.Order);
            return node.Type switch
            {
                ConditionNodeType.And => children.All(Visit),
                ConditionNodeType.Or => children.Any(Visit),
                ConditionNodeType.Not => !Visit(children.Single()),
                ConditionNodeType.Predicate => Predicate(node, values),
                _ => throw new InvalidOperationException("Unknown condition node.")
            };
        }
        return Visit(nodes.Single(x => !x.ParentId.HasValue));
    }

    private static bool Predicate(WorkflowExecutionSnapshot.Node node, IReadOnlyDictionary<string, object> values)
    {
        if (!values.TryGetValue(node.Field, out var actual)) throw new InvalidOperationException($"Condition field '{node.Field}' is missing.");
        if (node.Operator == ConditionOperator.IsNull) return actual == null;
        if (node.Operator == ConditionOperator.IsNotNull) return actual != null;
        if (actual == null) throw new InvalidOperationException($"Condition field '{node.Field}' is null.");
        int comparison = node.ValueType switch
        {
            ConditionValueType.Boolean when actual is bool b => b.CompareTo((bool)node.Value),
            ConditionValueType.Decimal when actual is decimal d => d.CompareTo((decimal)node.Value),
            ConditionValueType.Text or ConditionValueType.Choice when actual is string s => string.CompareOrdinal(s, (string)node.Value),
            ConditionValueType.Date when actual is DateOnly date => date.CompareTo((DateOnly)node.Value),
            ConditionValueType.DateTime when actual is DateTime dateTime => dateTime.Ticks.CompareTo(((DateTime)node.Value).Ticks),
            _ => throw new InvalidOperationException($"Condition field '{node.Field}' has the wrong type.")
        };
        return node.Operator switch
        {
            ConditionOperator.Equal => comparison == 0,
            ConditionOperator.NotEqual => comparison != 0,
            ConditionOperator.LessThan => comparison < 0,
            ConditionOperator.LessThanOrEqual => comparison <= 0,
            ConditionOperator.GreaterThan => comparison > 0,
            ConditionOperator.GreaterThanOrEqual => comparison >= 0,
            _ => throw new InvalidOperationException("Unknown condition operator.")
        };
    }

    private static Dictionary<string, object> CopyValues(IReadOnlyDictionary<string, object> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var copy = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var pair in values)
        {
            if (string.IsNullOrWhiteSpace(pair.Key) || pair.Value is not (null or string or bool or decimal or DateOnly or DateTime))
                throw new ArgumentException("Condition values must have nonempty keys and supported scalar types.", nameof(values));
            if (pair.Value is decimal d && (d <= -1000000000000000m || d >= 1000000000000000m || decimal.Round(d, 4) != d))
                throw new ArgumentException("Condition decimal is outside decimal(19,4).", nameof(values));
            copy.Add(pair.Key, pair.Value);
        }
        return copy;
    }

    private static void CheckTime(DateTime time)
    {
        if (time.Kind != DateTimeKind.Utc) throw new ArgumentException("Event time must be UTC.");
    }
}

public sealed record WorkflowExecutionView(Guid InstanceId, Guid DefinitionId, int DefinitionVersion, Guid TenantScopeId,
    long Revision, Guid CurrentStepId, WorkflowExecutionStatus Status, WorkflowExecutionTask Task,
    IReadOnlyList<WorkflowExecutionHistory> History);