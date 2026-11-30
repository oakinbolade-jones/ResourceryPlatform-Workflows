namespace ResourceryPlatformWorkflow.Mailing;

public class MailingAppServiceImpl : MailingAppService, IMailingAppService
{
    private readonly MailDeliveryService _mailDeliveryService;

    public MailingAppServiceImpl(MailDeliveryService mailDeliveryService)
    {
        _mailDeliveryService = mailDeliveryService;
    }

    public Task SendAsync(MailRequestDto input)
    {
        return _mailDeliveryService.SendAsync(input);
    }
}
