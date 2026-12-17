using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using NSubstitute;
using Shouldly;
using ResourceryPlatformWorkflow.Workflow.Permissions;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Data;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Users;
using Xunit;

namespace ResourceryPlatformWorkflow.Workflow.ServiceWorkflows;

public class ServiceWorkflowTaskScope_Tests : WorkflowApplicationTestBase
{
    [Fact]
    public void Task_service_requires_existing_task_permission()
    {
        Assert.Equal(WorkflowPermissions.ServiceWorkflowTasks.Default,
            typeof(ServiceWorkflowTaskAppService).GetCustomAttribute<AuthorizeAttribute>()!.Policy);
        Assert.Equal(WorkflowPermissions.ServiceWorkflowTasks.Update,
            typeof(ServiceWorkflowTaskAppService).GetMethod(nameof(ServiceWorkflowTaskAppService.GetDashboardTasksAsync))!
                .GetCustomAttribute<AuthorizeAttribute>()!.Policy);
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, null)]
    [InlineData(true, "00000000-0000-0000-0000-000000000000")]
    [InlineData(false, "2e701e62-0953-4dd3-910b-dc6cc93ccb0d")]
    public async Task Missing_or_unauthenticated_user_fails_before_query(bool authenticated, string id)
    {
        var repository = Substitute.For<IRepository<ServiceWorkflowTask, Guid>>();
        var user = Substitute.For<ICurrentUser>();
        user.IsAuthenticated.Returns(authenticated);
        user.Id.Returns(id == null ? null : Guid.Parse(id));
        var service = new ServiceWorkflowTaskAppService(repository, null, user, Substitute.For<ICurrentTenant>(),
            GetRequiredService<Volo.Abp.Linq.IAsyncQueryableExecuter>());

        await Assert.ThrowsAsync<AbpAuthorizationException>(() => service.GetMyTasksAsync());
        Assert.Empty(repository.ReceivedCalls());
    }

    [Fact]
    public async Task My_tasks_are_filtered_by_user_and_tenant_in_the_database_even_if_tenant_filter_is_disabled()
    {
        var tenant = GetRequiredService<ICurrentTenant>();
        var filter = GetRequiredService<IDataFilter>();
        var repository = GetRequiredService<IRepository<ServiceWorkflowTask, Guid>>();
        var instances = GetRequiredService<IRepository<ServiceWorkflowInstance, Guid>>();
        var user = Substitute.For<ICurrentUser>();
        var me = Guid.NewGuid();
        var other = Guid.NewGuid();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        user.IsAuthenticated.Returns(true);
        user.Id.Returns(me);
        var service = new ServiceWorkflowTaskAppService(repository, null, user, tenant, GetRequiredService<Volo.Abp.Linq.IAsyncQueryableExecuter>());

        async Task<Guid> Seed(Guid? tenantId, Guid? assignee, string title)
        {
            var taskId = Guid.NewGuid();
            using (tenant.Change(tenantId))
            {
                await WithUnitOfWorkAsync(async () =>
                {
                    var instance = new ServiceWorkflowInstance(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
                    await instances.InsertAsync(instance, autoSave: true);
                    await repository.InsertAsync(new ServiceWorkflowTask(taskId, instance.Id,
                        Guid.NewGuid(), title, "description", assignee, null), autoSave: true);
                });
            }
            return taskId;
        }

        await Seed(tenantA, me, "mine-a");
        await Seed(tenantA, other, "other-a");
        await Seed(tenantA, null, "unassigned-a");
        await Seed(tenantB, me, "mine-b");
        await Seed(null, me, "mine-host");
        var deleted = await Seed(tenantA, me, "deleted");
        using (tenant.Change(tenantA))
            await WithUnitOfWorkAsync(() => repository.DeleteAsync(deleted, autoSave: true));

        using (tenant.Change(tenantA))
        {
            var legacy = await WithUnitOfWorkAsync(service.GetListAsync);
            Assert.Equal(new[] { "mine-a", "other-a", "unassigned-a" }, legacy.Select(x => x.Title).OrderBy(x => x));
        }

        using (tenant.Change(tenantA))
        using (filter.Disable<IMultiTenant>())
        {
            var result = await WithUnitOfWorkAsync(service.GetMyTasksAsync);
            Assert.Equal(new[] { "mine-a" }, result.Select(x => x.Title));
            user.Id.Returns(other);
            result = await WithUnitOfWorkAsync(service.GetMyTasksAsync);
            Assert.Equal(new[] { "other-a" }, result.Select(x => x.Title));
        }

        user.Id.Returns(me);
        using (tenant.Change(tenantB))
            Assert.Equal("mine-b", Assert.Single(await WithUnitOfWorkAsync(service.GetMyTasksAsync)).Title);
        using (tenant.Change(null))
        using (filter.Disable<IMultiTenant>())
            Assert.Equal("mine-host", Assert.Single(await WithUnitOfWorkAsync(service.GetMyTasksAsync)).Title);
    }

    [Fact]
    public async Task Admin_dashboard_is_paged_and_explicitly_tenant_scoped()
    {
        var tenant = GetRequiredService<ICurrentTenant>();
        var filter = GetRequiredService<IDataFilter>();
        var repository = GetRequiredService<IRepository<ServiceWorkflowTask, Guid>>();
        var instances = GetRequiredService<IRepository<ServiceWorkflowInstance, Guid>>();
        var user = Substitute.For<ICurrentUser>();
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        user.IsAuthenticated.Returns(true);
        user.Id.Returns(Guid.NewGuid());
        user.TenantId.Returns(tenantA);
        var service = new ServiceWorkflowTaskAppService(repository, null, user, tenant,
            GetRequiredService<Volo.Abp.Linq.IAsyncQueryableExecuter>());

        async Task Seed(Guid? tenantId, string title)
        {
            using (tenant.Change(tenantId))
            {
                await WithUnitOfWorkAsync(async () =>
                {
                    var instance = new ServiceWorkflowInstance(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
                    await instances.InsertAsync(instance, autoSave: true);
                    await repository.InsertAsync(new ServiceWorkflowTask(Guid.NewGuid(), instance.Id,
                        Guid.NewGuid(), title, "description", Guid.NewGuid(), null), autoSave: true);
                });
            }
        }

        await Seed(tenantA, "tenant-a-1");
        await Seed(tenantA, "tenant-a-2");
        await Seed(tenantB, "tenant-b");
        await Seed(null, "host-task");

        using (tenant.Change(null))
        {
            var claimScoped = await WithUnitOfWorkAsync(() => service.GetDashboardTasksAsync(0, 10));
            claimScoped.TotalCount.ShouldBe(2);
        }

        using (tenant.Change(tenantA))
        using (filter.Disable<IMultiTenant>())
        {
            var first = await WithUnitOfWorkAsync(() => service.GetDashboardTasksAsync(0, 1));
            first.TotalCount.ShouldBe(2);
            first.Items.Count.ShouldBe(1);
            var second = await WithUnitOfWorkAsync(() => service.GetDashboardTasksAsync(1, 1));
            second.TotalCount.ShouldBe(2);
            second.Items.Count.ShouldBe(1);
            (first.Items[0].Id == second.Items[0].Id).ShouldBeFalse();
            var filtered = await WithUnitOfWorkAsync(() => service.GetDashboardTasksAsync(0, 10, first.Items[0].ServiceWorkflowInstanceId));
            filtered.TotalCount.ShouldBe(1);
        }

        using (tenant.Change(tenantB))
        {
            user.TenantId.Returns(tenantA);
            await Assert.ThrowsAsync<AbpAuthorizationException>(() => service.GetDashboardTasksAsync());
        }
    }

    [Fact]
    public async Task Dashboard_rejects_unbounded_pages()
    {
        var user = Substitute.For<ICurrentUser>();
        var tenantId = Guid.NewGuid();
        user.IsAuthenticated.Returns(true);
        user.Id.Returns(Guid.NewGuid());
        user.TenantId.Returns(tenantId);
        using (GetRequiredService<ICurrentTenant>().Change(tenantId))
        {
            var service = new ServiceWorkflowTaskAppService(
                Substitute.For<IRepository<ServiceWorkflowTask, Guid>>(), null, user, GetRequiredService<ICurrentTenant>(),
                GetRequiredService<Volo.Abp.Linq.IAsyncQueryableExecuter>());
            await Assert.ThrowsAsync<UserFriendlyException>(() => service.GetDashboardTasksAsync(0, 1000));
        }
    }

    [Fact]
    public void Blocked_is_an_explicit_task_state()
    {
        var task = new ServiceWorkflowTask(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Task", "Description", null, null);
        task.Block();
        task.Status.ShouldBe(ServiceWorkflowTaskStatus.Blocked);
        task.CompletedAt.ShouldBeNull();
        task.Complete();
        task.CompletedAt.ShouldNotBeNull();
        task.Start();
        task.CompletedAt.ShouldBeNull();
    }

    [Fact]
    public async Task Instance_reads_do_not_request_task_or_history_details()
    {
        var repository = Substitute.For<IRepository<ServiceWorkflowInstance, Guid>>();
        var instance = new ServiceWorkflowInstance(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        repository.GetAsync(instance.Id, false).Returns(Task.FromResult(instance));
        repository.GetListAsync(false).Returns(Task.FromResult(new List<ServiceWorkflowInstance>()));
        var service = new ServiceWorkflowInstanceAppService(repository, null);

        var result = await service.GetAsync(instance.Id);

        Assert.Equal(instance.Id, result.Id);
        await repository.Received(1).GetAsync(instance.Id, includeDetails: false);
        await service.GetListAsync();
        await repository.Received(1).GetListAsync(includeDetails: false);
    }
}