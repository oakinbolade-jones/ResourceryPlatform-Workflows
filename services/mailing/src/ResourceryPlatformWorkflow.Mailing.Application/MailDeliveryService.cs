using Volo.Abp.Emailing;

namespace ResourceryPlatformWorkflow.Mailing;

public class MailDeliveryService
{
    private readonly IEmailSender _emailSender;
    private readonly IMailingTemplateService _templateService;

    public MailDeliveryService(IEmailSender emailSender, IMailingTemplateService templateService)
    {
        _emailSender = emailSender;
        _templateService = templateService;
    }

    public async Task SendAsync(MailRequestDto request)
    {
        var recipients = GetRecipients(request);
        var subject = request.Subject ?? request.TemplateName;
        var body = _templateService.Render(request.TemplateName, request.Model);

        foreach (var recipient in recipients)
        {
            await _emailSender.SendAsync(recipient, subject, body, true);
        }
    }

    public async Task SendAsync(MailRequestedEto request)
    {
        await SendAsync(new MailRequestDto
        {
            Recipient = request.Recipient,
            Recipients = request.Recipients,
            TemplateName = request.TemplateName,
            Subject = request.Subject,
            Model = request.Model
        });
    }

    private static IEnumerable<string> GetRecipients(MailRequestDto request)
    {
        var recipients = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(request.Recipient))
        {
            recipients.Add(request.Recipient.Trim());
        }

        foreach (var recipient in request.Recipients ?? Array.Empty<string>())
        {
            if (!string.IsNullOrWhiteSpace(recipient))
            {
                recipients.Add(recipient.Trim());
            }
        }

        if (recipients.Count == 0)
        {
            throw new ArgumentException("At least one recipient is required.");
        }

        return recipients;
    }
}
