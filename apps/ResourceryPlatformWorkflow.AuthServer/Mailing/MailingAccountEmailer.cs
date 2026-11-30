using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using ResourceryPlatformWorkflow.Mailing;
using Volo.Abp.Account.Emailing;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus.Distributed;
using Volo.Abp.Identity;

namespace ResourceryPlatformWorkflow.Mailing;

[Dependency(ReplaceServices = true)]
public class MailingAccountEmailer : IAccountEmailer, ITransientDependency
{
    private readonly IDistributedEventBus _eventBus;
    private readonly ILogger<MailingAccountEmailer> _logger;

    public MailingAccountEmailer(
        IDistributedEventBus eventBus,
        ILogger<MailingAccountEmailer> logger)
    {
        _eventBus = eventBus;
        _logger = logger;
    }

    public async Task SendPasswordResetLinkAsync(
        IdentityUser user,
        string resetToken,
        string appName,
        string? returnUrl,
        string? returnUrlHash)
    {
        if (string.IsNullOrWhiteSpace(user.Email))
        {
            throw new ArgumentException("The user email address is required.", nameof(user));
        }

        var resetLink = BuildResetLink(user.Id, appName, returnUrl, returnUrlHash, resetToken);

        await _eventBus.PublishAsync(new MailRequestedEto
        {
            Recipient = user.Email,
            TemplateName = "ForgotPassword",
            Subject = "Reset your SmartServe password",
            Model = new Dictionary<string, string>
            {
                ["displayName"] = user.Name ?? user.UserName,
                ["resetLink"] = resetLink
            }
        });

        _logger.LogInformation(
            "Published forgot-password mail event for user {UserId}.",
            user.Id);
    }

    private static string BuildResetLink(
        Guid userId,
        string appName,
        string? returnUrl,
        string? returnUrlHash,
        string resetToken)
    {
        var baseUrl = appName;

        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            baseUrl = "https://auth.smartserve.ecowas.int";
        }

        baseUrl = baseUrl.TrimEnd('/');
        var resetUrl = $"{baseUrl}/Account/ResetPassword";
        var queryParameters = new Dictionary<string, string>
        {
            ["userId"] = userId.ToString(),
            ["resetToken"] = resetToken
        };

        if (!string.IsNullOrWhiteSpace(returnUrl))
        {
            queryParameters["returnUrl"] = returnUrl;
        }

        if (!string.IsNullOrWhiteSpace(returnUrlHash))
        {
            queryParameters["returnUrlHash"] = returnUrlHash;
        }

        return QueryHelpers.AddQueryString(resetUrl, queryParameters);
    }
}
