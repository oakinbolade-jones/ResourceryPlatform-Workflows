using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Volo.Abp.Identity;
using Volo.Abp.Security.Claims;
using Volo.Abp.EventBus.Distributed;
using ResourceryPlatformWorkflow.Mailing;

namespace ResourceryPlatformWorkflow.Middleware;

public class ExternalProfileSynchronizationMiddleware(
    RequestDelegate next,
    ILogger<ExternalProfileSynchronizationMiddleware> logger,
    IDistributedEventBus eventBus
)
{
    private readonly RequestDelegate _next = next;
    private readonly ILogger<ExternalProfileSynchronizationMiddleware> _logger = logger;
    private readonly IDistributedEventBus _eventBus = eventBus;

    public async Task InvokeAsync(HttpContext context, IdentityUserManager userManager)
    {
        var isTokenEndpoint = context.Request.Path.StartsWithSegments("/connect/token");

        var principal = context.User;
        if (principal?.Identity?.IsAuthenticated != true)
        {
            await _next(context);
            return;
        }

        var userId = principal.FindFirstValue(AbpClaimTypes.UserId)
            ?? principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal.FindFirstValue("sub");

        var principalEmail = principal.FindFirstValue(AbpClaimTypes.Email)
            ?? principal.FindFirstValue(ClaimTypes.Email)
            ?? principal.FindFirstValue("email");

        if (string.IsNullOrWhiteSpace(userId))
        {
            await _next(context);
            return;
        }

        var givenName = principal.FindFirstValue(AbpClaimTypes.Name)
            ?? principal.FindFirstValue(ClaimTypes.GivenName)
            ?? principal.FindFirstValue("given_name");

        var surname = principal.FindFirstValue(AbpClaimTypes.SurName)
            ?? principal.FindFirstValue(ClaimTypes.Surname)
            ?? principal.FindFirstValue("family_name");

        var picture = principal.FindFirstValue("picture")
            ?? principal.FindFirstValue("photo");

        var user = await userManager.FindByIdAsync(userId);
        if (user == null && !string.IsNullOrWhiteSpace(principalEmail))
        {
            user = await userManager.FindByEmailAsync(principalEmail);
        }

        if (user != null)
        {
            var loginMailAttempted = context.Session.GetString("SmartServe.LoginMailSent");
            if (loginMailAttempted != "1")
            {
                _logger.LogInformation("Publishing login mail event for user {UserId}.", userId);
                await _eventBus.PublishAsync(new MailRequestedEto
                {
                    Recipient = user.Email,
                    TemplateName = "Login",
                    Subject = "Login notification",
                    Model = new Dictionary<string, string>
                    {
                        ["displayName"] = user.Name ?? user.UserName ?? user.Email
                    }
                });
                context.Session.SetString("SmartServe.LoginMailSent", "1");
                _logger.LogInformation("Login mail sent to user {UserId} ({Email})", userId, principalEmail);
            }

            var hasChanges = false;
            var nameUpdated = false;
            var surnameUpdated = false;

            if (!string.IsNullOrWhiteSpace(givenName)
                && string.IsNullOrWhiteSpace(user.Name))
            {
                user.Name = givenName;
                hasChanges = true;
                nameUpdated = true;
            }

            if (!string.IsNullOrWhiteSpace(surname)
                && string.IsNullOrWhiteSpace(user.Surname))
            {
                user.Surname = surname;
                hasChanges = true;
                surnameUpdated = true;
            }

            if (hasChanges)
            {
                await userManager.UpdateAsync(user);

                if (!string.IsNullOrWhiteSpace(user.Email))
                {
                    await _eventBus.PublishAsync(new MailRequestedEto
                    {
                        Recipient = user.Email,
                        TemplateName = "ManageProfile",
                        Subject = "Your SmartServe profile was updated",
                        Model = new Dictionary<string, string>
                        {
                            ["displayName"] = user.Name ?? user.UserName ?? user.Email
                        }
                    });
                }

                _logger.LogInformation(
                    "External profile synchronized for user {UserId}. NameUpdated: {NameUpdated}, SurnameUpdated: {SurnameUpdated}",
                    userId,
                    nameUpdated,
                    surnameUpdated
                );
            }

            if (!string.IsNullOrWhiteSpace(picture))
            {
                var userClaims = await userManager.GetClaimsAsync(user);
                var existingPictureClaim = userClaims.FirstOrDefault(c => c.Type == "picture");

                if (existingPictureClaim == null)
                {
                    await userManager.AddClaimAsync(user, new Claim("picture", picture));
                    _logger.LogInformation(
                        "External profile picture claim added for user {UserId}",
                        userId
                    );
                }
                else if (!string.Equals(existingPictureClaim.Value, picture, StringComparison.Ordinal))
                {
                    await userManager.ReplaceClaimAsync(
                        user,
                        existingPictureClaim,
                        new Claim("picture", picture)
                    );
                    _logger.LogInformation(
                        "External profile picture claim updated for user {UserId}",
                        userId
                    );
                }
            }
        }

        if (isTokenEndpoint)
        {
            await _next(context);

            if (context.Response.StatusCode >= 200 && context.Response.StatusCode < 300)
            {
                var tokenPrincipalEmail = context.Request.Form["username"].FirstOrDefault()
                    ?? context.Request.Form["email"].FirstOrDefault();

                IdentityUser? tokenUser = null;
                if (!string.IsNullOrWhiteSpace(tokenPrincipalEmail))
                {
                    tokenUser = await userManager.FindByNameAsync(tokenPrincipalEmail)
                        ?? await userManager.FindByEmailAsync(tokenPrincipalEmail);
                }

                if (tokenUser != null)
                {
                    await _eventBus.PublishAsync(new MailRequestedEto
                    {
                        Recipient = tokenUser.Email,
                        TemplateName = "Login",
                        Subject = "Login notification",
                        Model = new Dictionary<string, string>
                        {
                            ["displayName"] = tokenUser.Name ?? tokenUser.UserName ?? tokenUser.Email
                        }
                    });
                }
            }

            return;
        }

        await _next(context);
    }
}
