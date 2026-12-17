using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using ResourceryPlatformWorkflow.Workflow.Permissions;
using ResourceryPlatformWorkflow.Workflow.Requests;
using Volo.Abp;
using Volo.Abp.Application.Services;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Users;

namespace ResourceryPlatformWorkflow.Workflow.IncomingCorrespondences;

/// <summary>Read-only dashboard projection, separate from creator-only correspondence reads.</summary>
[Authorize(WorkflowPermissions.ServiceWorkflowTasks.Update)]
[RemoteService(IsEnabled = false)]
public class IncomingCorrespondenceDashboardAppService : ApplicationService, IIncomingCorrespondenceDashboardAppService
{
    private readonly IRepository<IncomingCorrespondenceRecord, Guid> _records;
    private readonly IRepository<CorrespondenceSubmissionReviewTask, Guid> _tasks;
    private readonly IRepository<Request, Guid> _requests;
    private readonly ICurrentUser _user;
    private readonly ICurrentTenant _tenant;
    private readonly IAsyncQueryableExecuter _executer;

    public IncomingCorrespondenceDashboardAppService(
        IRepository<IncomingCorrespondenceRecord, Guid> records,
        IRepository<CorrespondenceSubmissionReviewTask, Guid> tasks,
        IRepository<Request, Guid> requests,
        ICurrentUser user, ICurrentTenant tenant, IAsyncQueryableExecuter executer)
    {
        _records = records;
        _tasks = tasks;
        _requests = requests;
        _user = user;
        _tenant = tenant;
        _executer = executer;
    }

    /// <summary>Lists at most 50 submitted review tasks in the caller's validated tenant.</summary>
    public virtual async Task<CorrespondenceDashboardResponse> GetListAsync(int skipCount = 0)
    {
        var tenantId = _user.TenantId;
        if (!_user.IsAuthenticated || !_user.Id.HasValue || _user.Id == Guid.Empty ||
            !tenantId.HasValue || tenantId == Guid.Empty || (_tenant.Id.HasValue && _tenant.Id != tenantId))
            throw new AbpAuthorizationException();
        if (skipCount < 0 || skipCount > 10000)
            throw new UserFriendlyException("Skip count must be between 0 and 10000.");

        using var tenantScope = _tenant.Change(tenantId);
        var records = await _records.GetQueryableAsync();
        var requests = await _requests.GetQueryableAsync();
        var tasks = await _tasks.GetQueryableAsync();
        var page = await _executer.ToListAsync(
            (from record in records
             join request in requests on record.RequestId equals request.Id
             join task in tasks on new { Scope = record.TenantScopeId, RecordId = record.Id }
                 equals new { Scope = task.TenantScopeId, RecordId = task.CorrespondenceId }
             where !record.IsDeleted && !request.IsDeleted && record.TenantId == tenantId &&
                   record.TenantScopeId == tenantId && request.TenantId == tenantId &&
                   task.TenantId == tenantId && task.TenantScopeId == tenantId &&
                   request.RequestType == RequestType.IncommingCorrespondence
             orderby record.CreationTime descending, record.Id
             select new CorrespondenceDashboardItem(record.Id, request.Id, request.RequestTitle,
                 record.CreationTime, request.CreatorId, task.Revision))
            .Skip(skipCount).Take(51));
        return new CorrespondenceDashboardResponse(skipCount, page.Count > 50, page.Take(50).ToArray());
    }
}