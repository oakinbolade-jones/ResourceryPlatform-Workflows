using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;

namespace ResourceryPlatformWorkflow.Workflow.Transcriptions;

[ApiController]
[Area(WorkflowRemoteServiceConsts.ModuleName)]
[RemoteService(Name = WorkflowRemoteServiceConsts.RemoteServiceName)]
[Route("api/workflow/transcription-distribution")]
public class TranscriptionDistributionController(ITranscriptionDistributionAppService appService)
    : WorkflowController
{
    [HttpGet("{id}")]
    public Task<TranscriptionDistributionDto> GetAsync(Guid id) => appService.GetAsync(id);

    [HttpGet]
    [AllowAnonymous]
    public Task<List<TranscriptionDistributionDto>> GetListAsync() => appService.GetListAsync();

    [HttpPost]
    public Task<TranscriptionDistributionDto> CreateAsync(CreateUpdateTranscriptionDistributionDto input) => appService.CreateAsync(input);

    [HttpPut("{id}")]
    public Task<TranscriptionDistributionDto> UpdateAsync(Guid id, CreateUpdateTranscriptionDistributionDto input) => appService.UpdateAsync(id, input);

    [HttpDelete("{id}")]
    public Task DeleteAsync(Guid id) => appService.DeleteAsync(id);

    [HttpPost("share")]
    [AllowAnonymous]
    public Task ShareAsync(ShareTranscriptionDto input) => appService.ShareAsync(input);

    [HttpPost("preview-share")]
    [AllowAnonymous]
    public Task<string> PreviewShareAsync(PreviewShareTranscriptionDto input) => appService.PreviewShareAsync(input);

    [HttpPost("round-up")]
    [AllowAnonymous]
    public Task RoundUpAsync(RoundUpTranscriptionDto input) => appService.RoundUpAsync(input);

    [HttpPost("round-up/send")]
    [AllowAnonymous]
    public Task SendRoundUpAsync() => appService.SendRoundUpAsync();

    [HttpPost("round-up/preview")]
    [AllowAnonymous]
    public async Task<IActionResult> PreviewRoundUpAsync()
    {
        var html = await appService.PreviewRoundUpAsync();
        return Content(html, "text/html", Encoding.UTF8);
    }

    [HttpGet("round-up/preview")]
    [AllowAnonymous]
    public async Task<IActionResult> PreviewRoundUpGetAsync()
    {
        var html = await appService.PreviewRoundUpAsync();
        return Content(html, "text/html", Encoding.UTF8);
    }
}
