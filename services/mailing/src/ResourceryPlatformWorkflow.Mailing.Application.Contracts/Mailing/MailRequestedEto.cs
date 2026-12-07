using System;

namespace ResourceryPlatformWorkflow.Mailing
{
    public class MailRequestedEto
    {
        public string? Recipient { get; set; }
        public string[]? Recipients { get; set; }
        public string TemplateName { get; set; } = string.Empty;
        public string? Subject { get; set; }
        public Dictionary<string, string> Model { get; set; } = new();
        public MailAttachmentDto[] Attachments { get; set; } = Array.Empty<MailAttachmentDto>();
    }
}
