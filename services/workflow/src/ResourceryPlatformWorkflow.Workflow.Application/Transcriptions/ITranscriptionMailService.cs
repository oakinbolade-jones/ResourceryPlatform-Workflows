using System.Collections.Generic;
using System.Threading.Tasks;

namespace ResourceryPlatformWorkflow.Workflow.Transcriptions;

public interface ITranscriptionMailService
{
    Task ShareAsync(Transcription transcription, IReadOnlyCollection<TranscriptionDistribution> recipients);
    Task SendRoundOffAsync(IReadOnlyCollection<TranscriptionDistribution> recipients);
    Task<string> PreviewRoundOffAsync(Transcription transcription);
    Task<string> PreviewRoundOffTemplateAsync();
    Task RoundOffAsync(Transcription transcription, IReadOnlyCollection<TranscriptionDistribution> recipients);
}
