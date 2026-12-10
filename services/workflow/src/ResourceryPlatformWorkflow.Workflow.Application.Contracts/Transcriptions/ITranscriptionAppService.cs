using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace ResourceryPlatformWorkflow.Workflow.Transcriptions;

public interface ITranscriptionAppService : IApplicationService
{
    [AllowAnonymous]
    Task<TranscriptionDto> GetAsync(Guid id);
    [AllowAnonymous]
    Task<PagedResultDto<TranscriptionDto>> GetListAsync(GetTranscriptionListInput input);
    [AllowAnonymous]
    Task<TranscriptionDto> CreateAsync(CreateUpdateTranscriptionDto input);
    Task<TranscriptionDto> UpdateAsync(Guid id, UpdateTranscriptionDto input);
    [AllowAnonymous]
    Task<TranscriptionDto> UpdateSystemAsync(Guid id, UpdateTranscriptionDto input);
    Task DeleteAsync(Guid id);
    [AllowAnonymous]
    Task<TranscriptionDto> GetBySourceReferenceIdAsync(string sourceReferenceId);
    [AllowAnonymous]
    Task<TranscriptionDto> SaveTranscriptAsync(string sourceReferenceId, string transcript);
}
