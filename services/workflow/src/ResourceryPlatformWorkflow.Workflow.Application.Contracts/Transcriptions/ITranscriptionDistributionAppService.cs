using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Application.Services;

namespace ResourceryPlatformWorkflow.Workflow.Transcriptions;

public interface ITranscriptionDistributionAppService : IApplicationService
{
    Task<TranscriptionDistributionDto> GetAsync(Guid id);
    Task<List<TranscriptionDistributionDto>> GetListAsync();
    Task<TranscriptionDistributionDto> CreateAsync(CreateUpdateTranscriptionDistributionDto input);
    Task<TranscriptionDistributionDto> UpdateAsync(Guid id, CreateUpdateTranscriptionDistributionDto input);
    Task DeleteAsync(Guid id);
    [AllowAnonymous]
    Task ShareAsync(ShareTranscriptionDto input);
    [AllowAnonymous]
    Task<string> PreviewShareAsync(PreviewShareTranscriptionDto input);
    [AllowAnonymous]
    Task SendRoundOffAsync();
    [AllowAnonymous]
    Task RoundOffAsync(RoundOffTranscriptionDto input);
    [AllowAnonymous]
    Task<string> PreviewRoundOffAsync();
}
