using System;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;
using Volo.Abp.Auditing;

namespace ResourceryPlatformWorkflow.Workflow.IncomingCorrespondences;

/// <summary>Read recorded correspondence instructions as the request's tenant-scoped creator.</summary>
[Area(WorkflowRemoteServiceConsts.ModuleName)]
[RemoteService(Name = WorkflowRemoteServiceConsts.RemoteServiceName)]
[ApiController]
[Authorize]
[Route("api/workflow/incoming-correspondences")]
public class IncomingCorrespondenceController : WorkflowController
{
    private readonly IIncomingCorrespondenceAppService _service;
    public IncomingCorrespondenceController(IIncomingCorrespondenceAppService service) => _service = service;

    /// <summary>List correspondence records created by the authenticated tenant user.</summary>
    /// <remarks>Results do not establish review, approval or dispatch.</remarks>
    [HttpGet]
    [DisableAuditing]
    [ProducesResponseType(typeof(IncomingCorrespondenceListResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IncomingCorrespondenceListResponse> GetListAsync([Range(0, 10000)] int skipCount = 0)
    {
        Response.Headers.CacheControl = "no-store";
        return _service.GetListAsync(skipCount);
    }

    /// <summary>Get one correspondence and up to 50 recorded instructions.</summary>
    /// <response code="200">The correspondence and requested page.</response>
    /// <response code="400">The page offset is invalid.</response>
    /// <response code="401">Authentication is required.</response>
    /// <response code="403">A matching authenticated tenant identity is required.</response>
    /// <response code="404">No accessible correspondence exists.</response>
    [HttpGet("{id:guid}")]
    [DisableAuditing]
    [ProducesResponseType(typeof(IncomingCorrespondenceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IncomingCorrespondenceResponse> GetAsync(Guid id, [Range(0, 10000)] int skipCount = 0)
    {
        Response.Headers.CacheControl = "no-store";
        return _service.GetAsync(id, skipCount);
    }

    /// <summary>Find the correspondence record for a request created by the authenticated tenant user.</summary>
    /// <remarks>A result does not establish approval and contains no instructions or document metadata.</remarks>
    /// <response code="200">The accessible correspondence and request IDs.</response>
    /// <response code="401">Authentication is required.</response>
    /// <response code="403">A matching authenticated tenant identity is required.</response>
    /// <response code="404">No accessible correspondence exists for the request.</response>
    [HttpGet("by-request/{requestId:guid}")]
    [DisableAuditing]
    [ProducesResponseType(typeof(IncomingCorrespondenceDiscoveryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IncomingCorrespondenceDiscoveryResponse> GetByRequestAsync(Guid requestId)
    {
        Response.Headers.CacheControl = "no-store";
        return _service.GetByRequestAsync(requestId);
    }

    /// <summary>Get the creator's unassigned submission review work item.</summary>
    /// <remarks>No assignment, review, approval or handoff is implied. Older submissions may not have a work item.</remarks>
    [HttpGet("{id:guid}/submission-review-task")]
    [DisableAuditing]
    [ProducesResponseType(typeof(CorrespondenceSubmissionReviewTaskResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<CorrespondenceSubmissionReviewTaskResponse> GetSubmissionReviewTaskAsync(Guid id)
    {
        Response.Headers.CacheControl = "no-store";
        return _service.GetSubmissionReviewTaskAsync(id);
    }

    /// <summary>Submit a new incoming correspondence as the authenticated tenant user.</summary>
    /// <remarks>Retry using the same submission ID and identical data. This does not constitute review, approval or dispatch.</remarks>
    [HttpPost]
    [DisableAuditing]
    [ProducesResponseType(typeof(IncomingCorrespondenceDiscoveryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IncomingCorrespondenceDiscoveryResponse> SubmitAsync([FromBody] SubmitIncomingCorrespondenceRequest input)
    {
        Response.Headers.CacheControl = "no-store";
        return _service.SubmitAsync(input);
    }
}