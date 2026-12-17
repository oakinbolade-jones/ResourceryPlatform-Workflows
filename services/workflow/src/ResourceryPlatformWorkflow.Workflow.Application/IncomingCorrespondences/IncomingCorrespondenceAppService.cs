using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Authorization;
using ResourceryPlatformWorkflow.Workflow.Requests;
using Volo.Abp;
using Volo.Abp.Application.Services;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Uow;
using Volo.Abp.Users;

namespace ResourceryPlatformWorkflow.Workflow.IncomingCorrespondences;

/// <summary>Creator-scoped submission and reading in the authenticated tenant.</summary>
[Authorize]
[RemoteService(IsEnabled = false)]
public class IncomingCorrespondenceAppService : ApplicationService, IIncomingCorrespondenceAppService
{
    private const string SubmissionMarker = "IncomingCorrespondenceSubmissionV1";
    public const int PageSize = 50;
    public const int MaximumSkipCount = 10000;

    private readonly IRepository<IncomingCorrespondenceRecord, Guid> _records;
    private readonly IRepository<CorrespondenceMinuteEntry, Guid> _minutes;
    private readonly IRepository<CorrespondenceSubmissionReviewTask, Guid> _reviewTasks;
    private readonly IRepository<Request, Guid> _requests;
    private readonly ICurrentUser _user;
    private readonly ICurrentTenant _tenant;
    private readonly IAsyncQueryableExecuter _executer;
    private readonly IUnitOfWorkManager _unitOfWorkManager;
    private readonly ILogger<IncomingCorrespondenceAppService> _logger;

    public IncomingCorrespondenceAppService(
        IRepository<IncomingCorrespondenceRecord, Guid> records,
        IRepository<CorrespondenceMinuteEntry, Guid> minutes,
        IRepository<CorrespondenceSubmissionReviewTask, Guid> reviewTasks,
        IRepository<Request, Guid> requests,
        ICurrentUser user,
        ICurrentTenant tenant,
        IAsyncQueryableExecuter executer,
        IUnitOfWorkManager unitOfWorkManager,
        ILogger<IncomingCorrespondenceAppService> logger)
    {
        _records = records;
        _minutes = minutes;
        _reviewTasks = reviewTasks;
        _requests = requests;
        _user = user;
        _tenant = tenant;
        _executer = executer;
        _unitOfWorkManager = unitOfWorkManager;
        _logger = logger;
    }

    /// <summary>Lists records visible to the authenticated tenant creator.</summary>
    public virtual async Task<IncomingCorrespondenceListResponse> GetListAsync(int skipCount = 0)
    {
        var (tenantId, userId) = GetAuthenticatedIdentity();
        using var tenantScope = _tenant.Change(tenantId);
        ValidateSkipCount(skipCount);
        var authorized = await GetAuthorizedRecordsAsync(tenantId, userId);
        var requests = await _requests.GetQueryableAsync();
        var page = await _executer.ToListAsync(
            (from record in authorized
             join request in requests on record.RequestId equals request.Id
             orderby record.CreationTime descending, record.Id
             select new IncomingCorrespondenceListItem(record.Id, request.Id, request.RequestTitle, record.CreationTime))
            .Skip(skipCount).Take(PageSize + 1));
        return new IncomingCorrespondenceListResponse(skipCount, page.Count > PageSize, page.Take(PageSize).ToArray());
    }

    public virtual async Task<IncomingCorrespondenceResponse> GetAsync(Guid id, int skipCount = 0)
    {
        var (tenantId, userId) = GetAuthenticatedIdentity();
        using var tenantScope = _tenant.Change(tenantId);
        ValidateSkipCount(skipCount);

        var authorized = (await GetAuthorizedRecordsAsync(tenantId, userId)).Where(record => record.Id == id);
        var header = await _executer.FirstOrDefaultAsync(authorized.Select(x => new { x.Id, x.RequestId }));
        if (header == null)
            throw new EntityNotFoundException(typeof(IncomingCorrespondenceRecord), id);

        // Reapply the full authorization join in the minute query; the request may have changed
        // after the header query. Never use an earlier authorization result as a capability.
        var minutes = await _minutes.GetQueryableAsync();
        var page = await _executer.ToListAsync(
            (from record in authorized
             join minute in minutes on record.Id equals minute.CorrespondenceId
             where !minute.IsDeleted && minute.TenantId == tenantId && minute.TenantScopeId == tenantId
             orderby minute.CreationTime, minute.Id
             select new CorrespondenceMinuteResponse(minute.Id, minute.Text))
            .Skip(skipCount).Take(PageSize + 1));

        return new IncomingCorrespondenceResponse(header.Id, header.RequestId, skipCount,
            page.Count > PageSize, page.Take(PageSize).ToArray());
    }

    public virtual async Task<IncomingCorrespondenceDiscoveryResponse> GetByRequestAsync(Guid requestId)
    {
        var (tenantId, userId) = GetAuthenticatedIdentity();
        using var tenantScope = _tenant.Change(tenantId);
        var authorized = await GetAuthorizedRecordsAsync(tenantId, userId);
        var result = await _executer.FirstOrDefaultAsync(
            authorized.Where(record => record.RequestId == requestId)
                .Select(record => new IncomingCorrespondenceDiscoveryResponse(record.Id, record.RequestId)));
        return result ?? throw new EntityNotFoundException(typeof(IncomingCorrespondenceRecord));
    }

    /// <summary>Returns the creator's initial unassigned work item, if one was created.</summary>
    public virtual async Task<CorrespondenceSubmissionReviewTaskResponse> GetSubmissionReviewTaskAsync(Guid id)
    {
        var (tenantId, userId) = GetAuthenticatedIdentity();
        using var tenantScope = _tenant.Change(tenantId);
        var records = await GetAuthorizedRecordsAsync(tenantId, userId);
        var tasks = await _reviewTasks.GetQueryableAsync();
        var result = await _executer.FirstOrDefaultAsync(
            from record in records
            join task in tasks on new { Scope = record.TenantScopeId, RecordId = record.Id }
                equals new { Scope = task.TenantScopeId, RecordId = task.CorrespondenceId }
            where record.Id == id && task.TenantId == tenantId && task.TenantScopeId == tenantId &&
                  task.CreatorId == userId
            select new CorrespondenceSubmissionReviewTaskResponse(task.Id, record.Id, task.Revision));
        return result ?? throw new EntityNotFoundException(typeof(CorrespondenceSubmissionReviewTask));
    }

    /// <summary>Records a new submission; no review, approval or handoff is implied.</summary>
    public virtual async Task<IncomingCorrespondenceDiscoveryResponse> SubmitAsync(SubmitIncomingCorrespondenceRequest input)
    {
        var (tenantId, userId) = GetAuthenticatedIdentity();
        using var tenantScope = _tenant.Change(tenantId);
        if (input == null || input.SubmissionId == Guid.Empty || input.ServiceId == Guid.Empty ||
            string.IsNullOrWhiteSpace(input.Title) || input.Title.Trim().Length > 256 ||
            (input.Description != null && input.Description.Trim().Length > RequestConsts.MaxRequestDescriptionLength))
            throw new UserFriendlyException("A submission ID, service ID and valid title are required.");

        var title = input.Title.Trim();
        var description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        // A caller may already have a nontransactional ambient unit of work.
        using var transaction = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true);
        var requests = await _requests.GetQueryableAsync();
        var existing = await _executer.FirstOrDefaultAsync(requests.Where(x => x.Id == input.SubmissionId &&
            !x.IsDeleted && x.TenantId == tenantId && x.CreatorId == userId));
        if (existing != null)
        {
            var records = await GetAuthorizedRecordsAsync(tenantId, userId);
            var record = await _executer.FirstOrDefaultAsync(records.Where(x => x.Id == input.SubmissionId && x.RequestId == existing.Id));
            if (existing.RequestType != RequestType.IncommingCorrespondence ||
                !existing.ExtraProperties.TryGetValue(SubmissionMarker, out var marker) || marker?.ToString() != "1" || record == null ||
                existing.ServiceId != input.ServiceId || existing.RequestTitle != title || existing.Description != description)
                throw new UserFriendlyException("The submission ID cannot be reused with different data.");
            await transaction.CompleteAsync();
            return new IncomingCorrespondenceDiscoveryResponse(record.Id, existing.Id);
        }

        var request = new Request(input.SubmissionId, null, description, input.ServiceId,
            RequestType.IncommingCorrespondence, null, title);
        request.ExtraProperties[SubmissionMarker] = "1";
        await _requests.InsertAsync(request, autoSave: true);
        // Fail closed if audit/tenant population is disabled or incorrectly configured.
        if (request.TenantId != tenantId || request.CreatorId != userId)
            throw new Volo.Abp.Authorization.AbpAuthorizationException();
        var correspondence = new IncomingCorrespondenceRecord(input.SubmissionId, _tenant, request);
        await _records.InsertAsync(correspondence, autoSave: true);
        var reviewTask = new CorrespondenceSubmissionReviewTask(input.SubmissionId, _tenant, correspondence);
        await _reviewTasks.InsertAsync(reviewTask, autoSave: true);
        if (correspondence.CreatorId != userId || reviewTask.CreatorId != userId || reviewTask.TenantId != tenantId)
            throw new Volo.Abp.Authorization.AbpAuthorizationException();
        await transaction.CompleteAsync();
        return new IncomingCorrespondenceDiscoveryResponse(correspondence.Id, request.Id);
    }

    private (Guid TenantId, Guid UserId) GetAuthenticatedIdentity()
    {
        var authenticated = _user.IsAuthenticated;
        var hasUserId = _user.Id.HasValue && _user.Id != Guid.Empty;
        var hasTenantId = _user.TenantId.HasValue && _user.TenantId != Guid.Empty;
        var ambientTenantConflicts = _tenant.Id.HasValue && _tenant.Id != _user.TenantId;
        if (!authenticated || !hasUserId || !hasTenantId || ambientTenantConflicts)
        {
            _logger.LogWarning(
                "Incoming correspondence access denied: Authenticated={Authenticated}, HasUserId={HasUserId}, HasTenantId={HasTenantId}, HasAmbientTenant={HasAmbientTenant}, AmbientTenantConflicts={AmbientTenantConflicts}.",
                authenticated, hasUserId, hasTenantId, _tenant.Id.HasValue, ambientTenantConflicts);
            throw new Volo.Abp.Authorization.AbpAuthorizationException();
        }

        // Tenant resolution can be absent on the API request even when the validated JWT
        // carries the user's tenant. Each operation scopes its data access to that claim.
        return (_user.TenantId.Value, _user.Id.Value);
    }

    private static void ValidateSkipCount(int skipCount)
    {
        if (skipCount < 0 || skipCount > MaximumSkipCount)
            throw new UserFriendlyException($"Skip count must be between 0 and {MaximumSkipCount}.");
    }

    private async Task<IQueryable<IncomingCorrespondenceRecord>> GetAuthorizedRecordsAsync(Guid tenantId, Guid userId)
    {
        var records = await _records.GetQueryableAsync();
        var requests = await _requests.GetQueryableAsync();

        // All checks are explicit: filters may be disabled, and the request FK is not tenant-scoped.
        return from record in records
                         join request in requests on record.RequestId equals request.Id
                         where !record.IsDeleted && record.TenantId == tenantId &&
                               record.TenantScopeId == tenantId && !request.IsDeleted &&
                               request.TenantId == tenantId && request.CreatorId == userId &&
                               request.RequestType == RequestType.IncommingCorrespondence
                         select record;
    }
}