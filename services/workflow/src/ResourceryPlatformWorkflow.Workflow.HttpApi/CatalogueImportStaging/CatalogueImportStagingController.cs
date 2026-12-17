using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using ResourceryPlatformWorkflow.Workflow.Permissions;
using Volo.Abp;
using Volo.Abp.Auditing;

namespace ResourceryPlatformWorkflow.Workflow.CatalogueImportStaging;

/// <summary>Stages workbooks for review; does not import catalogue data or publish workflows.</summary>
[Area(WorkflowRemoteServiceConsts.ModuleName)]
[RemoteService(Name = WorkflowRemoteServiceConsts.RemoteServiceName)]
[ApiController]
[Route("api/workflow/catalogue-import-staging")]
public class CatalogueImportStagingController : WorkflowController
{
    private readonly ICatalogueImportStagingAppService _service;
    public CatalogueImportStagingController(ICatalogueImportStagingAppService service) => _service = service;

    /// <summary>Stage a workbook or return the existing batch for the same tenant and bytes.</summary>
    [HttpPost]
    [Authorize(WorkflowPermissions.CatalogueImportStaging.Create)]
    [DisableAuditing]
    [RequestSizeLimit(CatalogueImportLimits.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = CatalogueImportLimits.MaxRequestBytes)]
    public async Task<CatalogueImportBatchDto> StageAsync([FromForm] IFormFile file)
    {
        if (file == null || file.Length <= 0 || file.Length > CatalogueImportLimits.MaxFileBytes)
            throw new UserFriendlyException("Workbook must be between 1 byte and 10 MiB.");
        using var source = file.OpenReadStream();
        using var target = new MemoryStream();
        var buffer = new byte[8192];
        int read;
        while ((read = await source.ReadAsync(buffer)) > 0)
        {
            if (target.Length + read > CatalogueImportLimits.MaxFileBytes)
                throw new UserFriendlyException("Workbook exceeds the 10 MiB limit.");
            await target.WriteAsync(buffer.AsMemory(0, read));
        }
        return await _service.StageAsync(target.ToArray());
    }

    /// <summary>Get a tenant-scoped batch and its validation blockers.</summary>
    [HttpGet("{id:guid}")]
    [Authorize(WorkflowPermissions.CatalogueImportStaging.View)]
    public Task<CatalogueImportBatchDto> GetAsync(Guid id) => _service.GetAsync(id);

    /// <summary>Retrieve the exact staged source workbook.</summary>
    [HttpGet("{id:guid}/workbook")]
    [Authorize(WorkflowPermissions.CatalogueImportStaging.View)]
    public async Task<IActionResult> GetWorkbookAsync(Guid id)
    {
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.CacheControl = "no-store";
        return File(await _service.GetWorkbookAsync(id), "application/octet-stream", "staged-workbook.xlsx");
    }

    /// <summary>Get a page of staged source rows.</summary>
    [HttpGet("{id:guid}/rows")]
    [Authorize(WorkflowPermissions.CatalogueImportStaging.View)]
    public Task<CatalogueImportRowsDto> GetRowsAsync(Guid id, int skipCount = 0, int maxResultCount = 50) =>
        _service.GetRowsAsync(id, skipCount, maxResultCount);

    /// <summary>Preview service source rows for review; does not validate organization mappings or import data.</summary>
    [HttpGet("{id:guid}/services")]
    [Authorize(WorkflowPermissions.CatalogueImportStaging.View)]
    [DisableAuditing]
    public Task<CatalogueImportServicePreviewPageDto> GetServicePreviewAsync(Guid id, int skipCount = 0, int maxResultCount = 50)
    {
        Response.Headers.CacheControl = "no-store";
        return _service.GetServicePreviewAsync(id, skipCount, maxResultCount);
    }
}