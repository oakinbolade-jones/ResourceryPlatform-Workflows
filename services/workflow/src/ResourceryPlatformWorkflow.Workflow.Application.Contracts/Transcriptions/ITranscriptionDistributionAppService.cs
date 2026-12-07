using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace ResourceryPlatformWorkflow.Workflow.Transcriptions;

public interface ITranscriptionDistributionAppService : IApplicationService
{
    Task<TranscriptionDistributionDto> GetAsync(Guid id);
    Task<List<TranscriptionDistributionDto>> GetListAsync();
    Task<TranscriptionDistributionDto> CreateAsync(CreateUpdateTranscriptionDistributionDto input);
    Task<TranscriptionDistributionDto> UpdateAsync(Guid id, CreateUpdateTranscriptionDistributionDto input);
    Task DeleteAsync(Guid id);
    Task ShareAsync(ShareTranscriptionDto input);
    Task<string> PreviewShareAsync(PreviewShareTranscriptionDto input);
    Task SendRoundOffAsync();
    Task RoundOffAsync(RoundOffTranscriptionDto input);
    Task<string> PreviewRoundOffAsync();
}
