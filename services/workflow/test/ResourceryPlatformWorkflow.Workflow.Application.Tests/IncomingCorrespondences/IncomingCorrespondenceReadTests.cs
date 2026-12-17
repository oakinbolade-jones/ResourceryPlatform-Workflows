using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using ResourceryPlatformWorkflow.Workflow.EntityFrameworkCore;
using ResourceryPlatformWorkflow.Workflow.Permissions;
using ResourceryPlatformWorkflow.Workflow.Requests;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Users;
using Volo.Abp.Uow;
using Xunit;

namespace ResourceryPlatformWorkflow.Workflow.IncomingCorrespondences;

public class IncomingCorrespondenceReadTests : WorkflowApplicationTestBase
{
    [Fact]
    public async Task Owner_gets_bounded_pages_and_all_statuses_are_readable_but_not_approved_by_this_api()
    {
        using var fixture = new Fixture(GetRequiredService<IAsyncQueryableExecuter>());
        for (var i = 0; i < 51; i++) fixture.AddMinute($"instruction {i}");
        fixture.AddMinute("deleted", deleted: true);

        foreach (RequestStatus status in Enum.GetValues<RequestStatus>())
        {
            fixture.Execute("UPDATE Requests SET RequestStatus = $value", ("$value", (int)status));
            var discovery = await fixture.Service.GetByRequestAsync(fixture.RequestId);
            discovery.Id.ShouldBe(fixture.RecordId);
            discovery.RequestId.ShouldBe(fixture.RequestId);
            var first = await fixture.Service.GetAsync(fixture.RecordId);
            first.RequestId.ShouldBe(fixture.RequestId);
            first.Minutes.Count.ShouldBe(50);
            first.HasMore.ShouldBeTrue();
            first.Minutes.ShouldNotContain(x => x.Text == "deleted");
            var second = await fixture.Service.GetAsync(fixture.RecordId, 50);
            second.Minutes.Count.ShouldBe(1);
            second.HasMore.ShouldBeFalse();
            second.Minutes[0].Id.ShouldNotBe(first.Minutes[0].Id);
        }
        await Should.ThrowAsync<UserFriendlyException>(() => fixture.Service.GetAsync(fixture.RecordId, -1));
        await Should.ThrowAsync<UserFriendlyException>(() => fixture.Service.GetAsync(fixture.RecordId, 10001));
    }

    [Fact]
    public async Task List_is_bounded_and_only_returns_the_creator_and_tenant_records()
    {
        using var fixture = new Fixture(GetRequiredService<IAsyncQueryableExecuter>());
        for (var i = 0; i < 50; i++) fixture.AddRecord(fixture.TenantId, fixture.UserId);
        fixture.AddRecord(fixture.TenantId, Guid.NewGuid());
        fixture.AddRecord(Guid.NewGuid(), fixture.UserId);
        var first = await fixture.Service.GetListAsync();
        var second = await fixture.Service.GetListAsync(50);
        first.Items.Count.ShouldBe(50);
        first.HasMore.ShouldBeTrue();
        second.Items.Count.ShouldBe(1);
        second.HasMore.ShouldBeFalse();
        first.Items.Concat(second.Items).Select(x => x.Id).Distinct().Count().ShouldBe(51);
        first.Items.Concat(second.Items).ShouldContain(x => x.Id == fixture.RecordId && x.RequestId == fixture.RequestId && x.Title == "Subject");
        await fixture.Minutes.DidNotReceive().GetQueryableAsync();
        await Should.ThrowAsync<UserFriendlyException>(() => fixture.Service.GetListAsync(-1));
        await Should.ThrowAsync<UserFriendlyException>(() => fixture.Service.GetListAsync(10001));

        fixture.User.Id.Returns(Guid.NewGuid());
        (await fixture.Service.GetListAsync()).Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task Authentication_and_tenant_claim_must_match_ambient_tenant()
    {
        using var fixture = new Fixture(GetRequiredService<IAsyncQueryableExecuter>());
        async Task Denied()
        {
            await Should.ThrowAsync<AbpAuthorizationException>(() => fixture.Service.GetListAsync());
            await Should.ThrowAsync<AbpAuthorizationException>(() => fixture.Service.GetAsync(fixture.RecordId));
            await Should.ThrowAsync<AbpAuthorizationException>(() => fixture.Service.GetByRequestAsync(fixture.RequestId));
        }
        fixture.User.IsAuthenticated.Returns(false);
        await Denied();
        fixture.User.IsAuthenticated.Returns(true);
        fixture.User.Id.Returns((Guid?)null);
        await Denied();
        fixture.User.Id.Returns(Guid.Empty);
        await Denied();
        fixture.User.Id.Returns(fixture.UserId);
        fixture.User.TenantId.Returns((Guid?)null);
        await Denied();
        fixture.User.TenantId.Returns(Guid.Empty);
        await Denied();
        fixture.User.TenantId.Returns(fixture.TenantId);
        fixture.Tenant.Id.Returns(Guid.NewGuid());
        await Denied();
    }

    [Fact]
    public async Task Owner_scope_type_and_deletion_are_checked_without_global_filters()
    {
        using var fixture = new Fixture(GetRequiredService<IAsyncQueryableExecuter>());
        async Task Missing()
        {
            (await fixture.Service.GetListAsync()).Items.ShouldBeEmpty();
            await Should.ThrowAsync<EntityNotFoundException>(() => fixture.Service.GetAsync(fixture.RecordId));
            await Should.ThrowAsync<EntityNotFoundException>(() => fixture.Service.GetByRequestAsync(fixture.RequestId));
        }
        fixture.User.Id.Returns(Guid.NewGuid());
        await Missing();
        fixture.User.Id.Returns(fixture.UserId);
        fixture.Execute("UPDATE Requests SET CreatorId = NULL");
        await Missing();
        fixture.Execute("UPDATE Requests SET CreatorId = $value", ("$value", fixture.UserId));
        fixture.Execute("UPDATE Requests SET TenantId = $value", ("$value", Guid.NewGuid()));
        await Missing(); // The database's RequestId FK permits this mismatched tenant.
        fixture.Execute("UPDATE Requests SET TenantId = $value", ("$value", fixture.TenantId));
        fixture.Execute("UPDATE Requests SET RequestType = 5");
        await Missing();
        fixture.Execute("UPDATE Requests SET RequestType = 2, IsDeleted = 1");
        await Missing();
        fixture.Execute("UPDATE Requests SET IsDeleted = 0");
        fixture.Execute("UPDATE IncomingCorrespondenceRecords SET IsDeleted = 1");
        await Missing();
        fixture.Execute("UPDATE IncomingCorrespondenceRecords SET IsDeleted = 0, TenantId = $value", ("$value", Guid.NewGuid()));
        await Missing();
        fixture.Execute("UPDATE IncomingCorrespondenceRecords SET TenantId = $value, TenantScopeId = $other", ("$value", fixture.TenantId), ("$other", Guid.NewGuid()));
        await Missing();
        await Should.ThrowAsync<EntityNotFoundException>(() => fixture.Service.GetAsync(Guid.NewGuid()));
        await Should.ThrowAsync<EntityNotFoundException>(() => fixture.Service.GetByRequestAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task A_director_role_does_not_bypass_the_creator_only_read_rule()
    {
        using var fixture = new Fixture(GetRequiredService<IAsyncQueryableExecuter>());
        fixture.AddMinute("private instruction");
        fixture.User.Id.Returns(Guid.NewGuid());
        fixture.User.IsInRole("Director").Returns(true);
        await Should.ThrowAsync<EntityNotFoundException>(() => fixture.Service.GetAsync(fixture.RecordId));
        await Should.ThrowAsync<EntityNotFoundException>(() => fixture.Service.GetByRequestAsync(fixture.RequestId));
    }

    [Fact]
    public async Task Minute_permission_is_reserved_but_not_registered_or_granted_by_this_slice()
    {
        var permissions = await GetRequiredService<IPermissionDefinitionManager>().GetPermissionsAsync();
        WorkflowPermissions.IncomingCorrespondences.RecordMinute.ShouldBe("Workflows.IncomingCorrespondences.RecordMinute");
        permissions.ShouldNotContain(x => x.Name == WorkflowPermissions.IncomingCorrespondences.RecordMinute);
    }

    [Fact]
    public void Correspondence_contract_exposes_reads_and_creator_submission_only()
    {
        typeof(IIncomingCorrespondenceAppService).GetMethods().Select(x => x.Name)
            .OrderBy(x => x).ShouldBe(new[] { nameof(IIncomingCorrespondenceAppService.GetListAsync), nameof(IIncomingCorrespondenceAppService.GetAsync), nameof(IIncomingCorrespondenceAppService.GetByRequestAsync), nameof(IIncomingCorrespondenceAppService.GetSubmissionReviewTaskAsync), nameof(IIncomingCorrespondenceAppService.SubmitAsync) }.OrderBy(x => x));
        var actions = typeof(IncomingCorrespondenceController).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
        actions.Length.ShouldBe(5);
        actions.Count(x => x.GetCustomAttribute<HttpGetAttribute>() != null).ShouldBe(4);
        actions.Single(x => x.Name == nameof(IncomingCorrespondenceController.SubmitAsync)).GetCustomAttribute<HttpPostAttribute>().ShouldNotBeNull();
        actions.Single(x => x.Name == nameof(IncomingCorrespondenceController.GetByRequestAsync))
            .GetCustomAttribute<HttpGetAttribute>().Template.ShouldBe("by-request/{requestId:guid}");
        actions.All(x => x.GetCustomAttribute<Volo.Abp.Auditing.DisableAuditingAttribute>() != null).ShouldBeTrue();
        typeof(IncomingCorrespondenceAppService).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .Select(x => x.Name).OrderBy(x => x).ShouldBe(new[] { nameof(IncomingCorrespondenceAppService.GetListAsync), nameof(IncomingCorrespondenceAppService.GetAsync), nameof(IncomingCorrespondenceAppService.GetByRequestAsync), nameof(IncomingCorrespondenceAppService.GetSubmissionReviewTaskAsync), nameof(IncomingCorrespondenceAppService.SubmitAsync) }.OrderBy(x => x));
        typeof(IncomingCorrespondenceDiscoveryResponse).GetProperties().Select(x => x.Name).OrderBy(x => x)
            .ShouldBe(new[] { "Id", "RequestId" });
    }

    [Fact]
    public void Client_selected_request_status_is_not_approval_evidence()
    {
        var input = new CreateUpdateRequestDto { RequestStatus = RequestStatus.Approved };
        var request = new Request(Guid.NewGuid(), null, null, Guid.NewGuid(), RequestType.IncommingCorrespondence, null, "Subject");
        request.SetRequestStatus(input.RequestStatus);
        request.RequestStatus.ShouldBe(RequestStatus.Approved);
    }

    [Fact]
    public async Task Minute_scope_is_explicitly_checked_even_with_invalid_database_rows()
    {
        using var fixture = new Fixture(GetRequiredService<IAsyncQueryableExecuter>());
        fixture.AddMinute("visible");
        fixture.AddMinute("wrong tenant");
        fixture.Execute("UPDATE CorrespondenceMinuteEntries SET TenantId = $value WHERE Text = 'wrong tenant'", ("$value", Guid.NewGuid()));
        fixture.AddMinute("wrong scope");
        fixture.Execute("UPDATE CorrespondenceMinuteEntries SET TenantScopeId = $value WHERE Text = 'wrong scope'", ("$value", Guid.NewGuid()));
        var result = await fixture.Service.GetAsync(fixture.RecordId);
        result.Minutes.Count.ShouldBe(1);
        result.Minutes[0].Text.ShouldBe("visible");
    }

    [Fact]
    public async Task Controller_and_service_require_authorization_and_get_is_no_store()
    {
        typeof(IncomingCorrespondenceController).GetCustomAttribute<AuthorizeAttribute>().ShouldNotBeNull();
        typeof(IncomingCorrespondenceAppService).GetCustomAttribute<AuthorizeAttribute>().ShouldNotBeNull();
        typeof(IncomingCorrespondenceAppService).GetCustomAttribute<RemoteServiceAttribute>().IsEnabled.ShouldBeFalse();
        typeof(IIncomingCorrespondenceAppService).GetCustomAttribute<RemoteServiceAttribute>().IsEnabled.ShouldBeFalse();
        var service = Substitute.For<IIncomingCorrespondenceAppService>();
        var id = Guid.NewGuid();
        service.GetAsync(id, 0).Returns(new IncomingCorrespondenceResponse(id, Guid.NewGuid(), 0, false, Array.Empty<CorrespondenceMinuteResponse>()));
        var controller = new IncomingCorrespondenceController(service) { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };
        service.GetListAsync(0).Returns(new IncomingCorrespondenceListResponse(0, false, Array.Empty<IncomingCorrespondenceListItem>()));
        (await controller.GetListAsync()).Items.ShouldBeEmpty();
        controller.Response.Headers.CacheControl.ToString().ShouldBe("no-store");
        controller.Response.Headers.CacheControl = "";
        (await controller.GetAsync(id)).Id.ShouldBe(id);
        controller.Response.Headers.CacheControl.ToString().ShouldBe("no-store");
        var requestId = Guid.NewGuid();
        service.GetByRequestAsync(requestId).Returns(new IncomingCorrespondenceDiscoveryResponse(id, requestId));
        controller.Response.Headers.CacheControl = "";
        (await controller.GetByRequestAsync(requestId)).Id.ShouldBe(id);
        controller.Response.Headers.CacheControl.ToString().ShouldBe("no-store");
        await service.Received(1).GetByRequestAsync(requestId);
    }

    [Fact]
    public async Task Discovery_does_not_read_minutes_and_rechecks_access_on_each_call()
    {
        using var fixture = new Fixture(GetRequiredService<IAsyncQueryableExecuter>());
        fixture.AddMinute("sensitive text");
        (await fixture.Service.GetByRequestAsync(fixture.RequestId)).Id.ShouldBe(fixture.RecordId);
        await fixture.Minutes.DidNotReceive().GetQueryableAsync();
        fixture.Execute("UPDATE Requests SET CreatorId = $value", ("$value", Guid.NewGuid()));
        await Should.ThrowAsync<EntityNotFoundException>(() => fixture.Service.GetByRequestAsync(fixture.RequestId));
        await fixture.Minutes.DidNotReceive().GetQueryableAsync();
    }

    [Fact]
    public async Task Admin_dashboard_lists_only_valid_tenant_review_tasks_without_creator_restriction()
    {
        using var fixture = new Fixture(GetRequiredService<IAsyncQueryableExecuter>());
        typeof(IncomingCorrespondenceDashboardAppService).GetCustomAttribute<AuthorizeAttribute>().Policy
            .ShouldBe(WorkflowPermissions.ServiceWorkflowTasks.Update);
        fixture.Execute("INSERT INTO CorrespondenceSubmissionReviewTasks (Id,TenantId,TenantScopeId,CorrespondenceId,Revision,CreatorId,ExtraProperties,ConcurrencyStamp,CreationTime) VALUES ($id,$tenant,$tenant,$record,0,$user,'{}','stamp','2026-01-01')",
            ("$id", Guid.NewGuid()), ("$tenant", fixture.TenantId), ("$record", fixture.RecordId), ("$user", fixture.UserId));
        fixture.User.Id.Returns(Guid.NewGuid());
        var result = await fixture.Dashboard.GetListAsync();
        result.Items.Count.ShouldBe(1);
        result.Items[0].RequestId.ShouldBe(fixture.RequestId);
        result.Items[0].RequesterUserId.ShouldBe(fixture.UserId);
        fixture.Execute("UPDATE Requests SET TenantId = $value", ("$value", Guid.NewGuid()));
        (await fixture.Dashboard.GetListAsync()).Items.ShouldBeEmpty();
        fixture.User.TenantId.Returns(Guid.NewGuid());
        await Should.ThrowAsync<AbpAuthorizationException>(() => fixture.Dashboard.GetListAsync());
    }

    [Fact]
    public async Task Review_task_read_rechecks_creator_tenant_and_record_and_does_not_backfill_legacy()
    {
        using var fixture = new Fixture(GetRequiredService<IAsyncQueryableExecuter>());
        await Should.ThrowAsync<EntityNotFoundException>(() => fixture.Service.GetSubmissionReviewTaskAsync(fixture.RecordId));
        fixture.Execute("INSERT INTO CorrespondenceSubmissionReviewTasks (Id,TenantId,TenantScopeId,CorrespondenceId,Revision,CreatorId,ExtraProperties,ConcurrencyStamp,CreationTime) VALUES ($id,$tenant,$tenant,$record,0,$user,'{}','stamp','2026-01-01')",
            ("$id", Guid.NewGuid()), ("$tenant", fixture.TenantId), ("$record", fixture.RecordId), ("$user", fixture.UserId));
        (await fixture.Service.GetSubmissionReviewTaskAsync(fixture.RecordId)).Revision.ShouldBe(0);
        fixture.Execute("UPDATE CorrespondenceSubmissionReviewTasks SET CreatorId = $value", ("$value", Guid.NewGuid()));
        await Should.ThrowAsync<EntityNotFoundException>(() => fixture.Service.GetSubmissionReviewTaskAsync(fixture.RecordId));
        fixture.Execute("UPDATE CorrespondenceSubmissionReviewTasks SET CreatorId = $value", ("$value", fixture.UserId));
        fixture.Execute("UPDATE CorrespondenceSubmissionReviewTasks SET TenantId = $value", ("$value", Guid.NewGuid()));
        await Should.ThrowAsync<EntityNotFoundException>(() => fixture.Service.GetSubmissionReviewTaskAsync(fixture.RecordId));
        fixture.Execute("UPDATE CorrespondenceSubmissionReviewTasks SET TenantId = $value", ("$value", fixture.TenantId));
        fixture.Execute("UPDATE Requests SET IsDeleted = 1");
        await Should.ThrowAsync<EntityNotFoundException>(() => fixture.Service.GetSubmissionReviewTaskAsync(fixture.RecordId));
    }

    [Fact]
    public async Task Discovery_hides_other_tenants_or_orphaned_records_even_with_filters_disabled()
    {
        using var fixture = new Fixture(GetRequiredService<IAsyncQueryableExecuter>());
        var otherTenant = Guid.NewGuid();
        fixture.User.TenantId.Returns(otherTenant);
        fixture.Tenant.Id.Returns(otherTenant);
        // Even the same user ID in another tenant must not discover this record.
        await Should.ThrowAsync<EntityNotFoundException>(() => fixture.Service.GetByRequestAsync(fixture.RequestId));
        fixture.User.TenantId.Returns(fixture.TenantId);
        fixture.Tenant.Id.Returns(fixture.TenantId);
        fixture.Execute("DELETE FROM Requests WHERE Id = $id", ("$id", fixture.RequestId));
        await Should.ThrowAsync<EntityNotFoundException>(() => fixture.Service.GetByRequestAsync(fixture.RequestId));
        await Should.ThrowAsync<EntityNotFoundException>(() => fixture.Service.GetByRequestAsync(Guid.Empty));
    }

    private sealed class Fixture : IDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly WorkflowDbContext _context;
        public readonly Guid TenantId = Guid.NewGuid();
        public readonly Guid UserId = Guid.NewGuid();
        public readonly Guid RequestId = Guid.NewGuid();
        public readonly Guid RecordId = Guid.NewGuid();
        public readonly ICurrentUser User = Substitute.For<ICurrentUser>();
        public readonly ICurrentTenant Tenant = Substitute.For<ICurrentTenant>();
        public readonly IRepository<CorrespondenceMinuteEntry, Guid> Minutes = Substitute.For<IRepository<CorrespondenceMinuteEntry, Guid>>();
        public readonly IncomingCorrespondenceAppService Service;
        public readonly IncomingCorrespondenceDashboardAppService Dashboard;

        public Fixture(IAsyncQueryableExecuter executer)
        {
            _connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=False");
            _connection.Open();
            _connection.CreateCollation("Latin1_General_100_BIN2", string.CompareOrdinal);
            _connection.CreateFunction<string, int>("LEN", value => value?.TrimEnd().Length ?? 0);
            _context = new WorkflowDbContext(new DbContextOptionsBuilder<WorkflowDbContext>().UseSqlite(_connection).Options);
            _context.Database.EnsureCreated();
            Execute("PRAGMA ignore_check_constraints = ON"); // Exercise defense against corrupt data, not constraints.
            const string auditColumns = "ExtraProperties,ConcurrencyStamp,CreationTime,IsDeleted";
            const string auditValues = "'{}','stamp','2026-01-01',0";
            Execute($"INSERT INTO Requests (Id,TenantId,CreatorId,RequestTitle,RequestType,RequestStatus,ServiceId,DocumentMigrationStatus,{auditColumns}) VALUES ($id,$tenant,$user,'Subject',2,0,$service,0,{auditValues})", ("$id", RequestId), ("$tenant", TenantId), ("$user", UserId), ("$service", Guid.NewGuid()));
            Execute($"INSERT INTO IncomingCorrespondenceRecords (Id,TenantId,TenantScopeId,RequestId,{auditColumns}) VALUES ($id,$tenant,$tenant,$request,{auditValues})", ("$id", RecordId), ("$tenant", TenantId), ("$request", RequestId));

            var records = Substitute.For<IRepository<IncomingCorrespondenceRecord, Guid>>();
            var reviewTasks = Substitute.For<IRepository<CorrespondenceSubmissionReviewTask, Guid>>();
            var requests = Substitute.For<IRepository<Request, Guid>>();
            records.GetQueryableAsync().Returns(Task.FromResult(_context.IncomingCorrespondenceRecords.IgnoreQueryFilters()));
            Minutes.GetQueryableAsync().Returns(Task.FromResult(_context.CorrespondenceMinuteEntries.IgnoreQueryFilters()));
            reviewTasks.GetQueryableAsync().Returns(Task.FromResult(_context.CorrespondenceSubmissionReviewTasks.IgnoreQueryFilters()));
            requests.GetQueryableAsync().Returns(Task.FromResult(_context.Requests.IgnoreQueryFilters()));
            User.IsAuthenticated.Returns(true);
            User.Id.Returns(UserId);
            User.TenantId.Returns(TenantId);
            Tenant.Id.Returns(TenantId);
            Service = new IncomingCorrespondenceAppService(records, Minutes, reviewTasks, requests, User, Tenant, executer,
                Substitute.For<IUnitOfWorkManager>(), Substitute.For<Microsoft.Extensions.Logging.ILogger<IncomingCorrespondenceAppService>>());
            Dashboard = new IncomingCorrespondenceDashboardAppService(records, reviewTasks, requests, User, Tenant, executer);
        }

        public void AddMinute(string text, bool deleted = false) => Execute(
            "INSERT INTO CorrespondenceMinuteEntries (Id,TenantId,TenantScopeId,CorrespondenceId,Text,ExtraProperties,ConcurrencyStamp,CreationTime,IsDeleted) VALUES ($id,$tenant,$tenant,$record,$text,'{}','stamp','2026-01-01',$deleted)",
            ("$id", Guid.NewGuid()), ("$tenant", TenantId), ("$record", RecordId), ("$text", text), ("$deleted", deleted ? 1 : 0));

        public void AddRecord(Guid tenant, Guid creator)
        {
            var requestId = Guid.NewGuid();
            Execute("INSERT INTO Requests (Id,TenantId,CreatorId,RequestTitle,RequestType,RequestStatus,ServiceId,DocumentMigrationStatus,ExtraProperties,ConcurrencyStamp,CreationTime,IsDeleted) VALUES ($id,$tenant,$user,'Subject',2,0,$service,0,'{}','stamp','2026-01-01',0)",
                ("$id", requestId), ("$tenant", tenant), ("$user", creator), ("$service", Guid.NewGuid()));
            Execute("INSERT INTO IncomingCorrespondenceRecords (Id,TenantId,TenantScopeId,RequestId,ExtraProperties,ConcurrencyStamp,CreationTime,IsDeleted) VALUES ($id,$tenant,$tenant,$request,'{}','stamp','2026-01-01',0)",
                ("$id", Guid.NewGuid()), ("$tenant", tenant), ("$request", requestId));
        }

        public void Execute(string sql, params (string Name, object Value)[] parameters)
        {
            using var command = _connection.CreateCommand();
            command.CommandText = sql;
            foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
            command.ExecuteNonQuery();
        }

        public void Dispose() { _context.Dispose(); _connection.Dispose(); }
    }
}