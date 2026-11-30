using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using ResourceryPlatformWorkflow.Mailing;
using Volo.Abp.Account;
using Volo.Abp.Account.Web;
using Volo.Abp.Account.Web.Pages.Account;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Identity;

namespace ResourceryPlatformWorkflow.AuthServer.Pages.Account;

public class RegisterModelWithMail : RegisterModel
{
    private readonly IDistributedEventBus _eventBus;

    public RegisterModelWithMail(
        IAccountAppService accountAppService,
        IAuthenticationSchemeProvider schemeProvider,
        IOptions<AbpAccountOptions> accountOptions,
        IdentityDynamicClaimsPrincipalContributorCache claimsPrincipalContributorCache,
        IDistributedEventBus eventBus)
        : base(accountAppService, schemeProvider, accountOptions, claimsPrincipalContributorCache)
    {
        _eventBus = eventBus;
    }

    public override async Task<IActionResult> OnPostAsync()
    {
        var result = await base.OnPostAsync();

        if (result is RedirectResult)
        {
            await _eventBus.PublishAsync(new MailRequestedEto
            {
                Recipient = Input.EmailAddress,
                TemplateName = "Register",
                Subject = "Welcome to SmartServe",
                Model = new Dictionary<string, string>
                {
                    ["displayName"] = Input.UserName
                }
            });
        }

        return result;
    }
}
