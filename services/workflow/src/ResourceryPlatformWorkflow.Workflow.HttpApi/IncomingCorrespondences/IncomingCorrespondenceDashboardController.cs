using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ResourceryPlatformWorkflow.Workflow.Permissions;
using Volo.Abp;
using Volo.Abp.Auditing;

namespace ResourceryPlatformWorkflow.Workflow.IncomingCorrespondences;

/// <summary>Tenant-scoped administrator monitoring of correspondence submissions.</summary>
[Area(WorkflowRemoteServiceConsts.ModuleName)]
[RemoteService(Name = WorkflowRemoteServiceConsts.RemoteServiceName)]
[ApiController]
[Authorize(WorkflowPermissions.ServiceWorkflowTasks.Update)]
[Route("api/workflow/incoming-correspondence-dashboard")]
public class IncomingCorrespondenceDashboardController : WorkflowController
{
    private readonly IIncomingCorrespondenceDashboardAppService _service;
    public IncomingCorrespondenceDashboardController(IIncomingCorrespondenceDashboardAppService service) => _service = service;

    /// <summary>Lists existing review work items, without implying assignment or approval.</summary>
    [HttpGet]
    [DisableAuditing]
    [ProducesResponseType(typeof(CorrespondenceDashboardResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<CorrespondenceDashboardResponse> GetListAsync([Range(0, 10000)] int skipCount = 0)
    {
        Response.Headers.CacheControl = "no-store";
        return _service.GetListAsync(skipCount);
    }
}