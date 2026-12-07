using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Application.Services;

namespace ResourceryPlatformWorkflow.Mailing;

public interface IMailingAppService : IApplicationService
{
    [AllowAnonymous]
    Task SendAsync(MailRequestDto input);

    [AllowAnonymous]
    Task<string> PreviewAsync(MailRequestDto input);
}
