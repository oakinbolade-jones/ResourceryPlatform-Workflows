using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ResourceryPlatformWorkflow.Workflow.Permissions;
using Volo.Abp;

namespace ResourceryPlatformWorkflow.Workflow.ServiceWorkflows;

[Area(WorkflowRemoteServiceConsts.ModuleName)]
[RemoteService(Name = WorkflowRemoteServiceConsts.RemoteServiceName)]
[Route("api/workflow/service-workflow-tasks")]
public class ServiceWorkflowTaskController(IServiceWorkflowTaskAppService appService)
    : WorkflowController,
        IServiceWorkflowTaskAppService
{
    private readonly IServiceWorkflowTaskAppService _appService = appService;

    [HttpGet("{id}")]
    public async Task<ServiceWorkflowTaskDto> GetAsync(Guid id)
    {
        return await _appService.GetAsync(id);
    }

    [HttpGet]
    public async Task<List<ServiceWorkflowTaskDto>> GetListAsync()
    {
        return await _appService.GetListAsync();
    }

    [Authorize(WorkflowPermissions.ServiceWorkflowTasks.Default)]
    [HttpGet("my-tasks")]
    public async Task<List<ServiceWorkflowTaskDto>> GetMyTasksAsync()
    {
        return await _appService.GetMyTasksAsync();
    }

    [Authorize(WorkflowPermissions.ServiceWorkflowTasks.Update)]
    [HttpGet("dashboard")]
    public Task<PagedResultDto<ServiceWorkflowTaskDto>> GetDashboardTasksAsync(int skipCount = 0, int maxResultCount = 100, Guid? serviceWorkflowInstanceId = null)
    {
        return _appService.GetDashboardTasksAsync(skipCount, maxResultCount, serviceWorkflowInstanceId);
    }

    [HttpPost]
    public async Task<ServiceWorkflowTaskDto> CreateAsync(CreateUpdateServiceWorkflowTaskDto input)
    {
        return await _appService.CreateAsync(input);
    }

    [HttpPut("{id}")]
    public async Task<ServiceWorkflowTaskDto> UpdateAsync(Guid id, CreateUpdateServiceWorkflowTaskDto input)
    {
        return await _appService.UpdateAsync(id, input);
    }

    [HttpDelete("{id}")]
    public async Task DeleteAsync(Guid id)
    {
        await _appService.DeleteAsync(id);
    }
}
