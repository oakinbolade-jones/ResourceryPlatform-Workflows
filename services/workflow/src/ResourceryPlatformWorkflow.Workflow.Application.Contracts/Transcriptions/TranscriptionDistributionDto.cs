using System;

namespace ResourceryPlatformWorkflow.Workflow.Transcriptions;

public class TranscriptionDistributionDto
{
    public Guid Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string Surname { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public bool ReceivesCompletionNotification { get; set; }
}

public class CreateUpdateTranscriptionDistributionDto
{
    public string Email { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string Surname { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public bool ReceivesCompletionNotification { get; set; }
}

public class ShareTranscriptionDto
{
    public Guid TranscriptionId { get; set; }
    public Guid[] DistributionIds { get; set; } = Array.Empty<Guid>();
    public string[] RecipientEmails { get; set; } = Array.Empty<string>();
}

public class PreviewShareTranscriptionDto
{
    public Guid TranscriptionId { get; set; }
}

public class RoundOffTranscriptionDto
{
    public Guid TranscriptionId { get; set; }
    public Guid[] DistributionIds { get; set; } = Array.Empty<Guid>();
    public string[] RecipientEmails { get; set; } = Array.Empty<string>();
}
