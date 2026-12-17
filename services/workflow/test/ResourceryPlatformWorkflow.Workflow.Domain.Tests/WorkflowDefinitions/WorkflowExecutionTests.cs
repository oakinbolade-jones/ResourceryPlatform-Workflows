using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NSubstitute;
using Shouldly;
using Volo.Abp.MultiTenancy;
using Xunit;

namespace ResourceryPlatformWorkflow.Workflow.WorkflowDefinitions;

public class WorkflowExecutionTests
{
    private static readonly DateTime Now = new(2026, 12, 16, 0, 0, 0, DateTimeKind.Utc);
    private static readonly IReadOnlyDictionary<string, object> Empty = new Dictionary<string, object>();

    private sealed class Graph
    {
        public readonly ICurrentTenant Tenant = Substitute.For<ICurrentTenant>();
        public readonly WorkflowDefinition Definition;
        public readonly List<WorkflowStep> Steps = new();
        public readonly List<WorkflowTransition> Transitions = new();
        public readonly List<WorkflowStepRole> Roles = new();
        public readonly List<ConditionSet> Sets = new();
        public readonly List<ConditionNode> Nodes = new();
        public readonly Guid RoleId = Guid.NewGuid();
        public readonly WorkflowStep Start, Task, Decision, Review, End;
        public readonly ConditionSet Set;

        public Graph(bool independent = false)
        {
            Tenant.Id.Returns(Guid.NewGuid());
            Definition = new WorkflowDefinition(Guid.NewGuid(), Tenant, independent ? null : Guid.NewGuid(), "workflow", "name", 7);
            Start = Step("start", DefinitionStepType.Start, 1);
            Task = Step("task", DefinitionStepType.Approval, 2);
            Decision = Step("decision", DefinitionStepType.Decision, 3);
            Review = Step("review", DefinitionStepType.Review, 4);
            End = Step("end", DefinitionStepType.End, 5);
            Roles.Add(new WorkflowStepRole(Guid.NewGuid(), Tenant, Definition.Id, Task.Id, RoleId, true,
                StepAssignmentMode.AnyEligible, StepOrganizationScopeMode.ExactOrganizationUnit));
            Roles.Add(new WorkflowStepRole(Guid.NewGuid(), Tenant, Definition.Id, Review.Id, RoleId, true,
                StepAssignmentMode.AnyEligible, StepOrganizationScopeMode.ExactOrganizationUnit));
            Set = new ConditionSet(Guid.NewGuid(), Tenant, Definition.Id, "condition"); Sets.Add(Set);
            Nodes.Add(new ConditionNode(Guid.NewGuid(), Tenant, Set.Id, null, 1, ConditionNodeType.Predicate,
                "amount", ConditionOperator.GreaterThan, ConditionValueType.Decimal, decimalValue: 5.0001m));
            Link(Start, Task, "next", true);
            Link(Task, Decision, "approve", true);
            Link(Task, End, "reject", true);
            Link(Task, Task, "return", true);
            Link(Decision, Review, "next", false, Set.Id);
            Link(Decision, End, "next", true, priority: 2);
            Link(Review, End, "approve", true);
        }

        public WorkflowStep Step(string code, DefinitionStepType type, int sequence)
        {
            var step = new WorkflowStep(Guid.NewGuid(), Tenant, Definition.Id, code, "title", type, sequence, true, false, true);
            Steps.Add(step); return step;
        }
        public void Link(WorkflowStep from, WorkflowStep to, string action, bool fallback, Guid? set = null, int priority = 1) =>
            Transitions.Add(new WorkflowTransition(Guid.NewGuid(), Tenant, Definition.Id, Guid.NewGuid().ToString(), from.Id, to.Id, action, priority, fallback, set));
        public WorkflowExecutionSnapshot Snapshot() => WorkflowExecutionSnapshot.Create(Definition, Steps, Transitions, Roles, Sets, Nodes);
        public WorkflowExecution Begin() => WorkflowExecution.Start(Guid.NewGuid(), Snapshot(), Guid.NewGuid(), Now, Empty);
        public WorkflowAuthorizedActor Actor(WorkflowExecution execution, string action, Guid? role = null, Guid? tenant = null,
            Guid? instance = null, long? task = null, long? revision = null)
        {
            var view = execution.GetView();
            return new WorkflowAuthorizedActor(Guid.NewGuid(), tenant ?? view.TenantScopeId, instance ?? view.InstanceId,
                task ?? view.Task.Id, revision ?? view.Revision, action, new[] { role ?? RoleId });
        }
        public void Predicate(ConditionOperator op, ConditionValueType? type = null, string text = null, decimal? number = null,
            bool? boolean = null, DateOnly? date = null, DateTime? dateTime = null)
        {
            Nodes.Clear();
            Nodes.Add(new ConditionNode(Guid.NewGuid(), Tenant, Set.Id, null, 1, ConditionNodeType.Predicate,
                "amount", op, type, text, number, boolean, date, dateTime));
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Independent_and_bound_definitions_can_be_snapshotted_and_executed(bool independent)
    {
        var graph = new Graph(independent);
        var snapshot = graph.Snapshot();
        snapshot.ServiceId.ShouldBe(graph.Definition.ServiceId);
        snapshot.ServiceId.HasValue.ShouldBe(!independent);
        var execution = WorkflowExecution.Start(Guid.NewGuid(), snapshot, Guid.NewGuid(), Now, Empty);
        execution.Act(graph.Actor(execution, "approve"), "approve", new Dictionary<string, object> { ["amount"] = 10m }, Now);
        execution.GetView().CurrentStepId.ShouldBe(graph.Review.Id);
    }

    [Fact]
    public void Approve_routes_conditionally_and_records_all_transitions()
    {
        var g = new Graph(); var e = g.Begin(); var first = e.GetView();
        first.DefinitionVersion.ShouldBe(7); first.Task.EligibleRoleId.ShouldBe(g.RoleId);
        var actor = g.Actor(e, "approve");
        e.Act(actor, "approve", new Dictionary<string, object> { ["amount"] = 5.0002m }, Now.AddSeconds(1), "ok");
        var view = e.GetView();
        view.CurrentStepId.ShouldBe(g.Review.Id); view.Revision.ShouldBe(1); view.Task.Id.ShouldNotBe(first.Task.Id);
        view.History.Count.ShouldBe(4); view.History[2].Comment.ShouldBe("ok"); view.History[2].ActorId.ShouldBe(actor.ActorId);
        view.History[3].Comment.ShouldBeNull();
        e.Act(g.Actor(e, "approve"), "approve", Empty, Now.AddSeconds(2));
        e.GetView().Status.ShouldBe(WorkflowExecutionStatus.Completed);
        Should.Throw<InvalidOperationException>(() => e.Act(actor, "approve", Empty, Now.AddSeconds(3)));
        first.History.Count.ShouldBe(2); // views are detached
    }

    [Fact]
    public void Reject_and_return_follow_graph_without_assuming_business_outcome()
    {
        var g = new Graph(); var e = g.Begin(); var old = g.Actor(e, "return");
        var taskId = e.GetView().Task.Id;
        e.Act(old, "return", Empty, Now);
        e.GetView().CurrentStepId.ShouldBe(g.Task.Id); e.GetView().Task.Id.ShouldNotBe(taskId);
        Should.Throw<UnauthorizedAccessException>(() => e.Act(old, "return", Empty, Now));
        e.Act(g.Actor(e, "reject"), "reject", Empty, Now);
        e.GetView().Status.ShouldBe(WorkflowExecutionStatus.Completed);
        e.GetView().History.Last().Action.ShouldBe("reject");
    }

    [Fact]
    public void Unauthorized_or_stale_assertions_never_change_state()
    {
        var g = new Graph(); var e = g.Begin(); var before = e.GetView();
        var assertions = new[] { g.Actor(e, "approve", role: Guid.NewGuid()), g.Actor(e, "approve", tenant: Guid.NewGuid()),
            g.Actor(e, "approve", instance: Guid.NewGuid()), g.Actor(e, "approve", task: 999),
            g.Actor(e, "approve", revision: 1), g.Actor(e, "reject") };
        foreach (var actor in assertions)
            Should.Throw<UnauthorizedAccessException>(() => e.Act(actor, "approve", Empty, Now));
        var after = e.GetView(); after.Revision.ShouldBe(before.Revision); after.Task.ShouldBe(before.Task);
        after.History.ShouldBe(before.History);
    }

    [Fact]
    public void Missing_wrong_type_or_unmatched_action_fails_atomically()
    {
        var g = new Graph(); var e = g.Begin(); var before = e.GetView(); var actor = g.Actor(e, "approve");
        Should.Throw<InvalidOperationException>(() => e.Act(actor, "approve", Empty, Now));
        Should.Throw<InvalidOperationException>(() => e.Act(actor, "approve", new Dictionary<string, object> { ["amount"] = "5" }, Now));
        Should.Throw<ArgumentException>(() => e.Act(actor, "approve", new Dictionary<string, object> { ["amount"] = 1.00001m }, Now));
        Should.Throw<InvalidOperationException>(() => e.Act(g.Actor(e, "unknown"), "unknown", Empty, Now));
        var after = e.GetView(); after.Task.ShouldBe(before.Task); after.Revision.ShouldBe(before.Revision); after.History.ShouldBe(before.History);
        e.Act(actor, "approve", new Dictionary<string, object> { ["amount"] = 5.0001m }, Now);
        e.GetView().Status.ShouldBe(WorkflowExecutionStatus.Completed); // default
    }

    [Fact]
    public void Snapshot_is_detached_from_source_collections_and_is_version_pinned()
    {
        var g = new Graph(); var snapshot = g.Snapshot();
        typeof(WorkflowDefinition).GetProperty(nameof(WorkflowDefinition.Version)).SetValue(g.Definition, 99);
        typeof(WorkflowStepRole).GetProperty(nameof(WorkflowStepRole.RoleId)).SetValue(g.Roles[0], Guid.NewGuid());
        typeof(ConditionNode).GetProperty(nameof(ConditionNode.DecimalValue)).SetValue(g.Nodes[0], 999m);
        g.Steps.Clear(); g.Transitions.Clear(); g.Nodes.Clear(); g.Roles.Clear(); g.Sets.Clear();
        var e = WorkflowExecution.Start(Guid.NewGuid(), snapshot, Guid.NewGuid(), Now, Empty);
        e.Act(g.Actor(e, "approve"), "approve", new Dictionary<string, object> { ["amount"] = 10m }, Now);
        e.GetView().DefinitionVersion.ShouldBe(7); e.GetView().CurrentStepId.ShouldBe(g.Review.Id);
    }

    [Fact]
    public void Branch_priority_precedes_default_regardless_of_default_priority()
    {
        var g = new Graph();
        g.Transitions.RemoveAll(x => x.FromStepId == g.Decision.Id);
        g.Link(g.Decision, g.End, "next", true, priority: 1);
        g.Link(g.Decision, g.Review, "next", false, g.Set.Id, 3);
        var second = new ConditionSet(Guid.NewGuid(), g.Tenant, g.Definition.Id, "second"); g.Sets.Add(second);
        g.Nodes.Add(new ConditionNode(Guid.NewGuid(), g.Tenant, second.Id, null, 1, ConditionNodeType.Predicate,
            "amount", ConditionOperator.GreaterThan, ConditionValueType.Decimal, decimalValue: 1m));
        g.Link(g.Decision, g.End, "next", false, second.Id, 2);
        var e = g.Begin(); e.Act(g.Actor(e, "approve"), "approve", new Dictionary<string, object> { ["amount"] = 10m }, Now);
        e.GetView().CurrentStepId.ShouldBe(g.End.Id);
        e.GetView().History.Last().TransitionId.ShouldBe(g.Transitions.Last().Id);
    }

    [Fact]
    public void Failed_automatic_routing_does_not_consume_the_task()
    {
        var g = new Graph();
        g.Transitions.RemoveAll(x => x.FromStepId == g.Decision.Id && x.IsDefault);
        var e = g.Begin(); var before = e.GetView(); var actor = g.Actor(e, "approve");
        Should.Throw<InvalidOperationException>(() => e.Act(actor, "approve", new Dictionary<string, object> { ["amount"] = 0m }, Now));
        e.GetView().Task.ShouldBe(before.Task); e.GetView().History.ShouldBe(before.History); e.GetView().Revision.ShouldBe(0);

        g = new Graph(); g.Transitions.RemoveAll(x => x.FromStepId == g.Decision.Id);
        g.Link(g.Decision, g.Decision, "next", false, g.Set.Id);
        g.Link(g.Decision, g.Review, "next", true, priority: 2);
        e = g.Begin(); before = e.GetView(); actor = g.Actor(e, "approve");
        Should.Throw<InvalidOperationException>(() => e.Act(actor, "approve", new Dictionary<string, object> { ["amount"] = 10m }, Now));
        e.GetView().Task.ShouldBe(before.Task); e.GetView().History.ShouldBe(before.History); e.GetView().Revision.ShouldBe(0);
    }

    [Fact]
    public void Rejects_unsupported_or_malformed_executable_graphs()
    {
        var g = new Graph(); g.Roles.Clear();
        Should.Throw<ArgumentException>(() => g.Snapshot());
        g = new Graph(); g.Nodes.Clear(); Should.Throw<ArgumentException>(() => g.Snapshot());
        g = new Graph(); g.Roles.Add(new WorkflowStepRole(Guid.NewGuid(), g.Tenant, g.Definition.Id, g.Task.Id, Guid.NewGuid(), false,
            StepAssignmentMode.Manual, StepOrganizationScopeMode.ExactOrganizationUnit));
        Should.Throw<ArgumentException>(() => g.Snapshot());
        g = new Graph(); g.Predicate(ConditionOperator.Equal, ConditionValueType.Decimal, number: 1.00001m);
        Should.Throw<ArgumentException>(() => g.Snapshot());
    }

    [Fact]
    public void Logical_trees_and_explicit_null_are_evaluated()
    {
        var g = new Graph(); g.Nodes.Clear(); var root = Guid.NewGuid(); var not = Guid.NewGuid();
        g.Nodes.Add(new ConditionNode(root, g.Tenant, g.Set.Id, null, 1, ConditionNodeType.And));
        g.Nodes.Add(new ConditionNode(Guid.NewGuid(), g.Tenant, g.Set.Id, root, 1, ConditionNodeType.Predicate, "x", ConditionOperator.IsNull));
        g.Nodes.Add(new ConditionNode(not, g.Tenant, g.Set.Id, root, 2, ConditionNodeType.Not));
        g.Nodes.Add(new ConditionNode(Guid.NewGuid(), g.Tenant, g.Set.Id, not, 1, ConditionNodeType.Predicate, "y", ConditionOperator.IsNotNull));
        var e = g.Begin(); var actor = g.Actor(e, "approve");
        Should.Throw<InvalidOperationException>(() => e.Act(actor, "approve", new Dictionary<string, object> { ["x"] = null }, Now));
        e.Act(actor, "approve", new Dictionary<string, object> { ["x"] = null, ["y"] = null }, Now);
        e.GetView().CurrentStepId.ShouldBe(g.Review.Id);
    }

    [Fact]
    public void Or_short_circuits_missing_fields_and_invalid_times_are_rejected()
    {
        var g = new Graph(); g.Nodes.Clear(); var root = Guid.NewGuid();
        g.Nodes.Add(new ConditionNode(root, g.Tenant, g.Set.Id, null, 1, ConditionNodeType.Or));
        g.Nodes.Add(new ConditionNode(Guid.NewGuid(), g.Tenant, g.Set.Id, root, 1, ConditionNodeType.Predicate, "x", ConditionOperator.IsNotNull));
        g.Nodes.Add(new ConditionNode(Guid.NewGuid(), g.Tenant, g.Set.Id, root, 2, ConditionNodeType.Predicate, "missing", ConditionOperator.IsNull));
        var e = g.Begin(); var actor = g.Actor(e, "approve");
        Should.Throw<ArgumentException>(() => e.Act(actor, "approve", Empty, DateTime.SpecifyKind(Now, DateTimeKind.Unspecified)));
        Should.Throw<ArgumentException>(() => e.Act(actor, "approve", Empty, Now.AddTicks(-1)));
        e.Act(actor, "approve", new Dictionary<string, object> { ["x"] = "present" }, Now);
        e.GetView().CurrentStepId.ShouldBe(g.Review.Id);
    }

    [Fact]
    public void Excessive_condition_depth_is_rejected_before_execution()
    {
        var g = new Graph(); g.Nodes.Clear(); Guid? parent = null;
        for (var i = 0; i < 128; i++)
        {
            var id = Guid.NewGuid();
            g.Nodes.Add(new ConditionNode(id, g.Tenant, g.Set.Id, parent, 1, ConditionNodeType.Not));
            parent = id;
        }
        g.Nodes.Add(new ConditionNode(Guid.NewGuid(), g.Tenant, g.Set.Id, parent, 1, ConditionNodeType.Predicate, "x", ConditionOperator.IsNull));
        Should.Throw<ArgumentException>(() => g.Snapshot()).Message.ShouldContain("maximum depth");
    }

    public static IEnumerable<object[]> Comparisons()
    {
        yield return new object[] { ConditionOperator.Equal, ConditionValueType.Decimal, 5m, 5m, true };
        yield return new object[] { ConditionOperator.NotEqual, ConditionValueType.Decimal, 5m, 6m, true };
        yield return new object[] { ConditionOperator.LessThan, ConditionValueType.Decimal, 5m, 4m, true };
        yield return new object[] { ConditionOperator.LessThanOrEqual, ConditionValueType.Decimal, 5m, 5m, true };
        yield return new object[] { ConditionOperator.GreaterThan, ConditionValueType.Decimal, 5m, 6m, true };
        yield return new object[] { ConditionOperator.GreaterThanOrEqual, ConditionValueType.Decimal, 5m, 5m, true };
        yield return new object[] { ConditionOperator.Equal, ConditionValueType.Text, "abc", "ABC", false };
        yield return new object[] { ConditionOperator.GreaterThan, ConditionValueType.Choice, "a", "b", true };
        yield return new object[] { ConditionOperator.Equal, ConditionValueType.Boolean, true, true, true };
        yield return new object[] { ConditionOperator.LessThan, ConditionValueType.Date, new DateOnly(2026, 1, 2), new DateOnly(2026, 1, 1), true };
        yield return new object[] { ConditionOperator.GreaterThan, ConditionValueType.DateTime, Now, Now.AddTicks(1), true };
    }

    [Theory]
    [MemberData(nameof(Comparisons))]
    public void Typed_comparisons_select_expected_branch(ConditionOperator op, ConditionValueType type, object expected, object actual, bool result)
    {
        var g = new Graph();
        g.Predicate(op, type, expected as string, expected is decimal n ? n : null, expected is bool b ? b : null,
            expected is DateOnly date ? date : null, expected is DateTime time ? time : null);
        var e = g.Begin(); e.Act(g.Actor(e, "approve"), "approve", new Dictionary<string, object> { ["amount"] = actual }, Now);
        e.GetView().CurrentStepId.ShouldBe(result ? g.Review.Id : g.End.Id);
    }

    [Fact]
    public void Concurrent_actions_with_the_same_assertion_have_one_winner()
    {
        var g = new Graph(); var e = g.Begin(); var actor = g.Actor(e, "return");
        var outcomes = new bool[2];
        Parallel.For(0, 2, i =>
        {
            try { e.Act(actor, "return", Empty, Now); outcomes[i] = true; }
            catch (UnauthorizedAccessException) { }
        });
        outcomes.Count(x => x).ShouldBe(1); e.GetView().Revision.ShouldBe(1); e.GetView().History.Count.ShouldBe(3);
    }
}