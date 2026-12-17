using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NSubstitute;
using ResourceryPlatformWorkflow.Workflow.Meetings;
using ResourceryPlatformWorkflow.Workflow.Requests;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Security.Claims;
using Volo.Abp.Validation;
using Xunit;

namespace ResourceryPlatformWorkflow.Workflow.IncomingCorrespondences;

public class IncomingCorrespondenceSubmissionTests : WorkflowApplicationTestBase
{
    [Fact]
    public async Task Submit_uses_authenticated_tenant_claim_when_ambient_tenant_is_unresolved()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var input = new SubmitIncomingCorrespondenceRequest
        {
            SubmissionId = Guid.NewGuid(), ServiceId = Guid.NewGuid(), Title = "Subject", Description = "Details"
        };
        using (GetRequiredService<ICurrentPrincipalAccessor>().Change(Principal(userId, tenantId)))
        {
            var service = GetRequiredService<IIncomingCorrespondenceAppService>();
            var first = await service.SubmitAsync(input);
            var retry = await service.SubmitAsync(input);
            first.ShouldBe(retry);
            var listed = await service.GetListAsync();
            listed.Items.ShouldContain(item => item.Id == first.Id && item.RequestId == first.RequestId);
            using (GetRequiredService<ICurrentTenant>().Change(tenantId))
            {
                await WithUnitOfWorkAsync(async () =>
                {
                    var request = await GetRequiredService<IRepository<Request, Guid>>().GetAsync(first.RequestId);
                    request.TenantId.ShouldBe(tenantId);
                    request.CreatorId.ShouldBe(userId);
                });
            }
        }
    }

    [Fact]
    public async Task Submit_is_creator_scoped_idempotent_and_does_not_set_approval()
    {
        var tenantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var service = GetRequiredService<IIncomingCorrespondenceAppService>();
        var tenant = GetRequiredService<ICurrentTenant>();
        var principal = GetRequiredService<ICurrentPrincipalAccessor>();
        var input = new SubmitIncomingCorrespondenceRequest { SubmissionId = Guid.NewGuid(), ServiceId = Guid.NewGuid(), Title = "  Subject ", Description = " description " };
        using (tenant.Change(tenantId))
        using (principal.Change(Principal(userId, tenantId)))
        {
            var first = await service.SubmitAsync(input);
            var second = await service.SubmitAsync(input);
            first.ShouldBe(second);
            first.Id.ShouldBe(input.SubmissionId);
            (await service.GetByRequestAsync(first.RequestId)).ShouldBe(first);
            var task = await service.GetSubmissionReviewTaskAsync(first.Id);
            task.Id.ShouldBe(input.SubmissionId);
            task.CorrespondenceId.ShouldBe(first.Id);
            task.Revision.ShouldBe(0);
            await Should.ThrowAsync<UserFriendlyException>(() => service.SubmitAsync(input with { Title = "Different" }));
            await WithUnitOfWorkAsync(async () =>
            {
                var request = await GetRequiredService<IRepository<Request, Guid>>().GetAsync(first.RequestId);
                request.CreatorId.ShouldBe(userId);
                request.TenantId.ShouldBe(tenantId);
                request.RequestStatus.ShouldBe(RequestStatus.Pending);
                request.RequestTitle.ShouldBe("Subject");
                request.Description.ShouldBe("description");
                (await GetRequiredService<IRepository<IncomingCorrespondenceRecord, Guid>>().GetCountAsync()).ShouldBe(1);
                (await GetRequiredService<IRepository<CorrespondenceMinuteEntry, Guid>>().GetCountAsync()).ShouldBe(0);
                var storedTask = await GetRequiredService<IRepository<CorrespondenceSubmissionReviewTask, Guid>>().GetAsync(task.Id);
                storedTask.CreatorId.ShouldBe(userId);
                storedTask.TenantId.ShouldBe(tenantId);
                storedTask.Revision.ShouldBe(0);
                (await GetRequiredService<IRepository<CorrespondenceSubmissionReviewTask, Guid>>().GetCountAsync()).ShouldBe(1);
            });
            var requests = GetRequiredService<IRequestAppService>();
            await Should.ThrowAsync<UserFriendlyException>(() => requests.CreateAsync(new CreateUpdateRequestDto { RequestType = RequestType.IncommingCorrespondence }));
            await Should.ThrowAsync<UserFriendlyException>(() => requests.UpdateAsync(first.RequestId, new CreateUpdateRequestDto { RequestType = RequestType.IncommingCorrespondence }));
            await Should.ThrowAsync<UserFriendlyException>(() => requests.UpdateAsync(first.RequestId, new CreateUpdateRequestDto { RequestType = RequestType.InternalMemorandum, ServiceId = Guid.NewGuid() }));
            await Should.ThrowAsync<UserFriendlyException>(() => requests.DeleteAsync(first.RequestId));
            await Should.ThrowAsync<UserFriendlyException>(() => requests.AddDocumentsAsync(first.RequestId, new List<CreateUpdateRequestDocumentDto>()));
            using (principal.Change(Principal(Guid.NewGuid(), tenantId)))
            {
                await Should.ThrowAsync<EntityNotFoundException>(() => service.GetAsync(first.Id));
                await Should.ThrowAsync<EntityNotFoundException>(() => service.GetSubmissionReviewTaskAsync(first.Id));
                await Should.ThrowAsync<BusinessException>(() => requests.GetAsync(first.RequestId));
            }
        }
        using (tenant.Change(Guid.NewGuid()))
        using (principal.Change(Principal(userId, tenantId)))
            await Should.ThrowAsync<AbpAuthorizationException>(() => service.SubmitAsync(input));

        using (tenant.Change(tenantId))
        using (principal.Change(Principal(userId, Guid.NewGuid())))
            await Should.ThrowAsync<AbpAuthorizationException>(() => service.SubmitAsync(input));
    }

    [Fact]
    public async Task Legacy_completed_status_does_not_trigger_correspondence_publication()
    {
        var repository = Substitute.For<IRepository<Request, Guid>>();
        var publisher = Substitute.For<ISharePointDocumentPublisher>();
        var request = new Request(Guid.NewGuid(), null, null, Guid.NewGuid(), RequestType.IncommingCorrespondence, null, "Subject");
        request.SetRequestStatus(RequestStatus.Completed);
        repository.FindAsync(request.Id, true, default).Returns(request);
        var manager = new RequestManager(repository, Substitute.For<IRepository<Meeting, Guid>>());
        var job = new PublishRequestDocumentsBackgroundJob(repository, manager, publisher, Substitute.For<ILogger<PublishRequestDocumentsBackgroundJob>>());
        await job.ExecuteAsync(new PublishRequestDocumentsJobArgs { RequestId = request.Id });
        await repository.DidNotReceiveWithAnyArgs().UpdateAsync(default, default, default);
        request.DocumentMigrationStatus.ShouldBe(DocumentMigrationStatus.NotStarted);
    }

    [Fact]
    public async Task Invalid_input_is_rejected_before_writing()
    {
        var tenantId = Guid.NewGuid();
        var service = GetRequiredService<IIncomingCorrespondenceAppService>();
        using (GetRequiredService<ICurrentTenant>().Change(tenantId))
        using (GetRequiredService<ICurrentPrincipalAccessor>().Change(Principal(Guid.NewGuid(), tenantId)))
        {
            await Should.ThrowAsync<AbpValidationException>(() => service.SubmitAsync(new SubmitIncomingCorrespondenceRequest()));
            await Should.ThrowAsync<AbpValidationException>(() => service.SubmitAsync(new SubmitIncomingCorrespondenceRequest { SubmissionId = Guid.NewGuid(), ServiceId = Guid.NewGuid(), Title = "  " }));
            await Should.ThrowAsync<UserFriendlyException>(() => service.SubmitAsync(new SubmitIncomingCorrespondenceRequest { Title = "Subject" }));
        }
    }

    private static ClaimsPrincipal Principal(Guid userId, Guid tenantId) => new(new ClaimsIdentity(new[]
    {
        new Claim(AbpClaimTypes.UserId, userId.ToString()),
        new Claim(AbpClaimTypes.TenantId, tenantId.ToString())
    }, "test"));
}