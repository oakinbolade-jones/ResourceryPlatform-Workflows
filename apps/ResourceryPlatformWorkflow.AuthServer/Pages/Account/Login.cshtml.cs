using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using ResourceryPlatformWorkflow.AuthServer.Permissions;
using ResourceryPlatformWorkflow.Mailing;
using Volo.Abp.Account.Web;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Identity;

namespace ResourceryPlatformWorkflow.AuthServer.Pages.Account
{
    public class LoginModel : Volo.Abp.Account.Web.Pages.Account.LoginModel
    {
        private readonly IDistributedEventBus _eventBus;
        private readonly TranscriptionPermissionGrantService _permissionGrantService;
        private readonly IdentityUserManager _identityUserManager;

        public LoginModel(
            IAuthenticationSchemeProvider schemeProvider,
            IOptions<AbpAccountOptions> accountOptions,
            IOptions<IdentityOptions> identityOptions,
            IdentityDynamicClaimsPrincipalContributorCache claimsPrincipalContributorCache,
            IWebHostEnvironment webHostEnvironment,
            IDistributedEventBus eventBus,
            TranscriptionPermissionGrantService permissionGrantService,
            IdentityUserManager identityUserManager
        ) : base(
            schemeProvider,
            accountOptions,
            identityOptions,
            claimsPrincipalContributorCache,
            webHostEnvironment
        )
        {
            _eventBus = eventBus;
            _permissionGrantService = permissionGrantService;
            _identityUserManager = identityUserManager;
        }

        public override async Task<IActionResult> OnPostAsync(string? returnUrl = null)
        {
            var result = await base.OnPostAsync(returnUrl);

            if (result is RedirectResult)
            {
                var userName = LoginInput?.UserNameOrEmailAddress?.Trim();
                if (!string.IsNullOrWhiteSpace(userName))
                {
                    await _permissionGrantService.GrantMissingAsync(userName);

                    var user = await _identityUserManager.FindByNameAsync(userName)
                        ?? await _identityUserManager.FindByEmailAsync(userName);
                    var recipientEmail = user?.Email?.Trim();

                    if (!string.IsNullOrWhiteSpace(recipientEmail))
                    {
                        await _eventBus.PublishAsync(new MailRequestedEto
                        {
                            Recipient = recipientEmail,
                            TemplateName = "Login",
                            Subject = "Login notification",
                            Model = new Dictionary<string, string>
                            {
                                ["displayName"] = user?.Name ?? user?.UserName ?? recipientEmail
                            }
                        });
                    }
                }
            }

            return result;
        }
    }
}
