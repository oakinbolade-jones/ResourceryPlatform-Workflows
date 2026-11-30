using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Volo.Abp;

namespace ResourceryPlatformWorkflow.Mailing;

[ApiController]
[Controller]
[Area(MailingRemoteServiceConsts.ModuleName)]
[RemoteService(Name = MailingRemoteServiceConsts.RemoteServiceName)]
[Route("api/Mailing/mail")]
public class MailController : MailingController
{
    private readonly IMailingAppService _mailingAppService;

    public MailController(IMailingAppService mailingAppService)
    {
        _mailingAppService = mailingAppService;
    }

    [HttpPost("send")]
    [AllowAnonymous]
    public Task SendAsync(MailRequestDto input)
    {
        return _mailingAppService.SendAsync(input);
    }
}
