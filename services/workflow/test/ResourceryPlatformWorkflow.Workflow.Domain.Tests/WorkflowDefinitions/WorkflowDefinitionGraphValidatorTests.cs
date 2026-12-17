using System;
using System.Collections.Generic;
using NSubstitute;
using Shouldly;
using Volo.Abp.MultiTenancy;
using Xunit;

namespace ResourceryPlatformWorkflow.Workflow.WorkflowDefinitions;

public class WorkflowDefinitionGraphValidatorTests
{
    private sealed class Graph
    {
        public readonly ICurrentTenant Tenant = Substitute.For<ICurrentTenant>();
        public readonly WorkflowDefinition Definition;
        public readonly List<WorkflowStep> Steps = new();
        public readonly List<WorkflowTransition> Transitions = new();
        public readonly List<WorkflowStepRole> Roles = new();
        public readonly List<ConditionSet> Sets = new();
        public readonly List<ConditionNode> Nodes = new();

        public Graph(bool independent = false)
        {
            Tenant.Id.Returns(Guid.NewGuid());
            Definition = new WorkflowDefinition(Guid.NewGuid(), Tenant, independent ? null : Guid.NewGuid(), "workflow", "name", 1);
            var start = Step("start", DefinitionStepType.Start, 1);
            var end = Step("end", DefinitionStepType.End, 2);
            Transitions.Add(new WorkflowTransition(Guid.NewGuid(), Tenant, Definition.Id, "next", start.Id, end.Id, "next", 1, true));
        }

        public WorkflowStep Step(string code, DefinitionStepType type, int sequence)
        {
            var step = new WorkflowStep(Guid.NewGuid(), Tenant, Definition.Id, code, "title", type, sequence, true, false, true);
            Steps.Add(step);
            return step;
        }

        public IReadOnlyList<string> Validate() => WorkflowDefinitionGraphValidator.Validate(Definition, Steps, Transitions, Roles, Sets, Nodes);
    }

    [Fact]
    public void Independent_definition_is_valid_but_empty_service_binding_is_not()
    {
        var graph = new Graph(independent: true);
        graph.Definition.ServiceId.ShouldBeNull();
        graph.Validate().ShouldBeEmpty();
        Should.Throw<ArgumentException>(() => new WorkflowDefinition(Guid.NewGuid(), graph.Tenant, Guid.Empty, "workflow", "name", 1));
        typeof(WorkflowDefinition).GetProperty(nameof(WorkflowDefinition.ServiceId)).SetValue(graph.Definition, Guid.Empty);
        graph.Validate().ShouldContain(x => x.Contains("identity or version"));
    }

    [Fact]
    public void Accepts_connected_graph_with_a_typed_condition_and_role()
    {
        var graph = new Graph();
        var set = new ConditionSet(Guid.NewGuid(), graph.Tenant, graph.Definition.Id, "condition");
        graph.Sets.Add(set);
        graph.Nodes.Add(new ConditionNode(Guid.NewGuid(), graph.Tenant, set.Id, null, 1, ConditionNodeType.Predicate,
            "amount", ConditionOperator.GreaterThan, ConditionValueType.Decimal, decimalValue: 5));
        graph.Roles.Add(new WorkflowStepRole(Guid.NewGuid(), graph.Tenant, graph.Definition.Id, graph.Steps[0].Id,
            Guid.NewGuid(), true, StepAssignmentMode.AnyEligible, StepOrganizationScopeMode.ExactOrganizationUnit));
        graph.Transitions.Clear();
        graph.Transitions.Add(new WorkflowTransition(Guid.NewGuid(), graph.Tenant, graph.Definition.Id, "next",
            graph.Steps[0].Id, graph.Steps[1].Id, "next", 1, false, set.Id));
        graph.Validate().ShouldBeEmpty();
    }

    [Fact]
    public void Rejects_unreachable_steps_bad_references_and_duplicate_branches()
    {
        var graph = new Graph();
        graph.Step("orphan", DefinitionStepType.Task, 3);
        graph.Transitions.Add(new WorkflowTransition(Guid.NewGuid(), graph.Tenant, graph.Definition.Id, "other",
            graph.Steps[0].Id, Guid.NewGuid(), "next", 1, true));
        var errors = graph.Validate();
        errors.ShouldContain(x => x.Contains("reachable"));
        errors.ShouldContain(x => x.Contains("invalid endpoints"));
        errors.ShouldContain(x => x.Contains("duplicate priorities"));
    }

    [Fact]
    public void Rejects_cross_tenant_records_and_wrong_role_step()
    {
        var graph = new Graph();
        var otherTenant = Substitute.For<ICurrentTenant>();
        otherTenant.Id.Returns(Guid.NewGuid());
        graph.Roles.Add(new WorkflowStepRole(Guid.NewGuid(), otherTenant, graph.Definition.Id, Guid.NewGuid(),
            Guid.NewGuid(), true, StepAssignmentMode.AnyEligible, StepOrganizationScopeMode.ExactOrganizationUnit));
        graph.Validate().ShouldContain(x => x.Contains("incorrectly scoped"));
        graph.Validate().ShouldContain(x => x.Contains("Role assignments"));
    }

    [Fact]
    public void Rejects_condition_cycles_and_bad_node_shapes()
    {
        var graph = new Graph();
        var set = new ConditionSet(Guid.NewGuid(), graph.Tenant, graph.Definition.Id, "condition");
        graph.Sets.Add(set);
        var root = Guid.NewGuid();
        var child = Guid.NewGuid();
        graph.Nodes.Add(new ConditionNode(root, graph.Tenant, set.Id, child, 1, ConditionNodeType.Not));
        graph.Nodes.Add(new ConditionNode(child, graph.Tenant, set.Id, root, 1, ConditionNodeType.Predicate,
            "amount", ConditionOperator.Equal, ConditionValueType.Decimal, textValue: "not a decimal"));
        graph.Validate().ShouldContain(x => x.Contains("single ordered tree"));
        graph.Validate().ShouldContain(x => x.Contains("invalid shape"));
    }

    [Fact]
    public void Rejects_disconnected_cycle_even_when_a_root_exists()
    {
        var graph = new Graph();
        var set = new ConditionSet(Guid.NewGuid(), graph.Tenant, graph.Definition.Id, "condition");
        graph.Sets.Add(set);
        var first = Guid.NewGuid(); var second = Guid.NewGuid();
        graph.Nodes.Add(new ConditionNode(Guid.NewGuid(), graph.Tenant, set.Id, null, 1, ConditionNodeType.Predicate,
            "field", ConditionOperator.IsNull));
        graph.Nodes.Add(new ConditionNode(first, graph.Tenant, set.Id, second, 1, ConditionNodeType.Not));
        graph.Nodes.Add(new ConditionNode(second, graph.Tenant, set.Id, first, 1, ConditionNodeType.Not));
        graph.Validate().ShouldContain(x => x.Contains("single ordered tree"));
    }
}