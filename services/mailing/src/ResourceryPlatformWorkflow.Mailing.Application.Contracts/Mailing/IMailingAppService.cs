using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace ResourceryPlatformWorkflow.Mailing;

public interface IMailingAppService : IApplicationService
{
    Task SendAsync(MailRequestDto input);
}
