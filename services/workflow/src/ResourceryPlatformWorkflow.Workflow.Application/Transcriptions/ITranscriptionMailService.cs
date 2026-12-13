using System.Collections.Generic;
using System.Threading.Tasks;

namespace ResourceryPlatformWorkflow.Workflow.Transcriptions;

public interface ITranscriptionMailService
{
    Task ShareAsync(Transcription transcription, IReadOnlyCollection<TranscriptionDistribution> recipients);
    Task SendRoundUpAsync(IReadOnlyCollection<TranscriptionDistribution> recipients);
    Task<string> PreviewRoundUpAsync(Transcription transcription);
    Task<string> PreviewRoundUpTemplateAsync();
    Task RoundUpAsync(Transcription transcription, IReadOnlyCollection<TranscriptionDistribution> recipients);
}
