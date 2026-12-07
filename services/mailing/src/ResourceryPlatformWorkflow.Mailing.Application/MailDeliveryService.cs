namespace ResourceryPlatformWorkflow.Mailing;

public class MailDeliveryService
{
    private readonly MicrosoftGraphMailDeliveryService _graphMailDeliveryService;

    public MailDeliveryService(MicrosoftGraphMailDeliveryService graphMailDeliveryService)
    {
        _graphMailDeliveryService = graphMailDeliveryService;
    }

    public Task SendAsync(MailRequestDto request)
    {
        return _graphMailDeliveryService.SendAsync(request);
    }

    public Task SendAsync(MailRequestedEto request)
    {
        return SendAsync(new MailRequestDto
        {
            Recipient = request.Recipient,
            Recipients = request.Recipients,
            TemplateName = request.TemplateName,
            Subject = request.Subject,
            Model = request.Model,
            Attachments = request.Attachments
        });
    }
}
