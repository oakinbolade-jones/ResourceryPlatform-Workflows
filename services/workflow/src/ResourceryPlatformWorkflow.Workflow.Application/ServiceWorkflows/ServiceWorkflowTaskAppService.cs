using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Application.Dtos;
using ResourceryPlatformWorkflow.Workflow.Permissions;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Users;
using Volo.Abp.Authorization;

namespace ResourceryPlatformWorkflow.Workflow.ServiceWorkflows;

[Authorize(WorkflowPermissions.ServiceWorkflowTasks.Default)]
public class ServiceWorkflowTaskAppService(
    IRepository<ServiceWorkflowTask, Guid> serviceWorkflowTaskRepository,
    ServiceWorkflowTaskManager serviceWorkflowTaskManager,
    ICurrentUser currentUser,
    ICurrentTenant currentTenant,
    IAsyncQueryableExecuter asyncExecuter
) : WorkflowAppService,
        IServiceWorkflowTaskAppService
{
    private readonly IRepository<ServiceWorkflowTask, Guid> _serviceWorkflowTaskRepository =
        serviceWorkflowTaskRepository;
    private readonly ServiceWorkflowTaskManager _serviceWorkflowTaskManager = serviceWorkflowTaskManager;
    private readonly IAsyncQueryableExecuter _asyncExecuter = asyncExecuter;

    public async Task<ServiceWorkflowTaskDto> GetAsync(Guid id)
    {
        var entity = await _serviceWorkflowTaskRepository.GetAsync(id);
        return Map(entity);
    }

    public async Task<List<ServiceWorkflowTaskDto>> GetListAsync()
    {
        var entities = await _serviceWorkflowTaskRepository.GetListAsync();
        return entities.Select(Map).ToList();
    }

    public async Task<List<ServiceWorkflowTaskDto>> GetMyTasksAsync()
    {
        var userId = currentUser.Id;
        if (!currentUser.IsAuthenticated || !userId.HasValue || userId == Guid.Empty)
        {
            throw new AbpAuthorizationException();
        }

        // Keep ABP's tenant and soft-delete filters enabled; the explicit tenant
        // predicate also prevents host scope or a disabled filter widening this query.
        var tenantId = currentTenant.Id;
        var entities = await _serviceWorkflowTaskRepository.GetListAsync(
            task => task.AssigneeUserId == userId.Value && task.TenantId == tenantId,
            includeDetails: false);
        return entities.Select(Map).ToList();
    }

    /// <summary>Returns a bounded, current-tenant task page for the workflow monitoring dashboard.</summary>
    [Authorize(WorkflowPermissions.ServiceWorkflowTasks.Update)]
    public async Task<PagedResultDto<ServiceWorkflowTaskDto>> GetDashboardTasksAsync(int skipCount = 0, int maxResultCount = 100, Guid? serviceWorkflowInstanceId = null)
    {
        var tenantId = currentUser.TenantId;
        if (!currentUser.IsAuthenticated || !currentUser.Id.HasValue || currentUser.Id == Guid.Empty ||
            !tenantId.HasValue || tenantId == Guid.Empty ||
            (currentTenant.Id.HasValue && currentTenant.Id != tenantId))
            throw new AbpAuthorizationException();
        if (skipCount < 0 || skipCount > 10000 || maxResultCount < 1 || maxResultCount > 200)
            throw new UserFriendlyException("Task page must use an offset from 0 to 10000 and a page size from 1 to 200.");

        using var tenantScope = currentTenant.Change(tenantId);
        // Keep this tenant-wide read separate from GetMyTasksAsync and pin the scope
        // explicitly even if a caller disables ABP's multi-tenant data filter.
        var query = (await _serviceWorkflowTaskRepository.GetQueryableAsync())
            .Where(task => task.TenantId == tenantId &&
                (!serviceWorkflowInstanceId.HasValue || task.ServiceWorkflowInstanceId == serviceWorkflowInstanceId.Value));
        var totalCount = await _asyncExecuter.CountAsync(query);
        var entities = await _asyncExecuter.ToListAsync(query
            .OrderByDescending(task => task.CreationTime)
            .ThenBy(task => task.Id)
            .Skip(skipCount)
            .Take(maxResultCount));
        return new PagedResultDto<ServiceWorkflowTaskDto>(totalCount, entities.Select(Map).ToList());
    }

    [Authorize(WorkflowPermissions.ServiceWorkflowTasks.Create)]
    public async Task<ServiceWorkflowTaskDto> CreateAsync(CreateUpdateServiceWorkflowTaskDto input)
    {
        Check.NotNull(input, nameof(input));

        var entity = await _serviceWorkflowTaskManager.CreateAsync(
            GuidGenerator.Create(),
            input.ServiceWorkflowInstanceId,
            input.ServiceWorkflowStepId,
            input.Title,
            input.Description,
            input.AssigneeUserId,
            input.DueDate,
            input.Status
        );

        return Map(entity);
    }

    [Authorize(WorkflowPermissions.ServiceWorkflowTasks.Update)]
    public async Task<ServiceWorkflowTaskDto> UpdateAsync(Guid id, CreateUpdateServiceWorkflowTaskDto input)
    {
        Check.NotNull(input, nameof(input));

        var entity = await _serviceWorkflowTaskManager.UpdateAsync(
            id,
            input.Title,
            input.Description,
            input.AssigneeUserId,
            input.DueDate,
            input.Status
        );

        return Map(entity);
    }

    [Authorize(WorkflowPermissions.ServiceWorkflowTasks.Delete)]
    public async Task DeleteAsync(Guid id)
    {
        await _serviceWorkflowTaskManager.DeleteAsync(id);
    }

    private static ServiceWorkflowTaskDto Map(ServiceWorkflowTask entity)
    {
        return new ServiceWorkflowTaskDto
        {
            Id = entity.Id,
            ServiceWorkflowInstanceId = entity.ServiceWorkflowInstanceId,
            ServiceWorkflowStepId = entity.ServiceWorkflowStepId,
            Title = entity.Title,
            Description = entity.Description,
            AssigneeUserId = entity.AssigneeUserId,
            Status = entity.Status,
            DueDate = entity.DueDate,
            CompletedAt = entity.CompletedAt,
            CreationTime = entity.CreationTime,
            CreatorId = entity.CreatorId,
            LastModificationTime = entity.LastModificationTime,
            LastModifierId = entity.LastModifierId,
            IsDeleted = entity.IsDeleted,
            DeleterId = entity.DeleterId,
            DeletionTime = entity.DeletionTime
        };
    }
}
