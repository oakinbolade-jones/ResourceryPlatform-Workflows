using System;
using System.Collections.Generic;

namespace ResourceryPlatformWorkflow.Mailing;

public class MailRequestDto
{
    public string? Recipient { get; set; }
    public string[]? Recipients { get; set; }
    public string TemplateName { get; set; } = string.Empty;
    public string? Subject { get; set; }
    public Dictionary<string, string> Model { get; set; } = new();
    public MailAttachmentDto[] Attachments { get; set; } = Array.Empty<MailAttachmentDto>();
}

public class MailAttachmentDto
{
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = "application/octet-stream";
    public string ContentBase64 { get; set; } = string.Empty;
    public string? ContentId { get; set; }
    public bool IsInline { get; set; }
}
