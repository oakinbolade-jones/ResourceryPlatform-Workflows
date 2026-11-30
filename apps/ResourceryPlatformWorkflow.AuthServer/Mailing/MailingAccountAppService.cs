using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Volo.Abp.Account;
using Volo.Abp.Account.Emailing;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Identity;

namespace ResourceryPlatformWorkflow.Mailing;

[Dependency(ReplaceServices = true)]
public class MailingAccountAppService : AccountAppService, ITransientDependency
{
    private readonly IDistributedEventBus _eventBus;

    public MailingAccountAppService(
        IdentityUserManager userManager,
        IIdentityRoleRepository roleRepository,
        IAccountEmailer accountEmailer,
        IdentitySecurityLogManager securityLogManager,
        IOptions<IdentityOptions> identityOptions,
        IDistributedEventBus eventBus)
        : base(userManager, roleRepository, accountEmailer, securityLogManager, identityOptions)
    {
        _eventBus = eventBus;
    }

    public override async Task<IdentityUserDto> RegisterAsync(RegisterDto input)
    {
        var user = await base.RegisterAsync(input);

        await _eventBus.PublishAsync(new MailRequestedEto
        {
            Recipient = user.Email,
            TemplateName = "Register",
            Subject = "Welcome to SmartServe Platform",
            Model = new Dictionary<string, string>
            {
                ["displayName"] = user.Name ?? user.UserName ?? user.Email
            }
        });

        return user;
    }
}
