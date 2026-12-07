using System.Threading.Tasks;

namespace ResourceryPlatformWorkflow.Mailing;

public class MailingAppServiceImpl : MailingAppService, IMailingAppService
{
    private readonly MailDeliveryService _mailDeliveryService;
    private readonly IMailingTemplateService _mailingTemplateService;

    public MailingAppServiceImpl(
        MailDeliveryService mailDeliveryService,
        IMailingTemplateService mailingTemplateService)
    {
        _mailDeliveryService = mailDeliveryService;
        _mailingTemplateService = mailingTemplateService;
    }

    public Task SendAsync(MailRequestDto input)
    {
        return _mailDeliveryService.SendAsync(input);
    }

    public Task<string> PreviewAsync(MailRequestDto input)
    {
        return Task.FromResult(_mailingTemplateService.Render(input.TemplateName, input.Model));
    }
}
