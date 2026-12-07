using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;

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

    [AllowAnonymous]
    public Task SendAsync(MailRequestDto input)
    {
        return _mailDeliveryService.SendAsync(input);
    }

    [AllowAnonymous]
    public Task<string> PreviewAsync(MailRequestDto input)
    {
        return Task.FromResult(_mailingTemplateService.Render(input.TemplateName, input.Model));
    }
}
