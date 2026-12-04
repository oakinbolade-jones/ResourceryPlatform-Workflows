using System;
using Volo.Abp.BackgroundJobs;

namespace ResourceryPlatformWorkflow.Workflow.Transcriptions;

[BackgroundJobName("workflow.transcription.poll-wipo")]
public class PollWipoTranscriptionBackgroundJobArgs
{
    public string SourceReferenceId { get; set; } = string.Empty;
    public string Language { get; set; } = "en";
    public string LockToken { get; set; } = string.Empty;
}
