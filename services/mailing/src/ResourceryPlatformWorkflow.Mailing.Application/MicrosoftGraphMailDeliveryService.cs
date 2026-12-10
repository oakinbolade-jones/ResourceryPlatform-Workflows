using System;
using System.Linq;
using Azure.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using Volo.Abp;

namespace ResourceryPlatformWorkflow.Mailing;

public class MicrosoftGraphMailDeliveryService
{
    private readonly MicrosoftGraphMailOptions _options;
    private readonly IMailingTemplateService _templateService;
    private readonly ILogger<MicrosoftGraphMailDeliveryService> _logger;

    public MicrosoftGraphMailDeliveryService(
        IOptions<MicrosoftGraphMailOptions> options,
        IMailingTemplateService templateService,
        ILogger<MicrosoftGraphMailDeliveryService> logger)
    {
        _options = options.Value;
        _templateService = templateService;
        _logger = logger;
    }

    public async Task SendAsync(MailRequestDto request, CancellationToken cancellationToken = default)
    {
        ValidateOptions();

        var recipients = GetRecipients(request);
        var subject = request.Subject ?? request.TemplateName;
        var body = _templateService.Render(request.TemplateName, request.Model);

        var credential = new ClientSecretCredential(
            _options.TenantId,
            _options.ClientId,
            _options.ClientSecret);

        var graphClient = new GraphServiceClient(credential, ["https://graph.microsoft.com/.default"]);

        var sentCount = 0;
        var failedRecipients = new List<string>();

        foreach (var recipient in recipients)
        {
            if (!IsValidEmail(recipient))
            {
                failedRecipients.Add(recipient);
                _logger.LogWarning("Skipping invalid recipient email address: {Recipient}", recipient);
                continue;
            }

            var attachments = (request.Attachments ?? Array.Empty<MailAttachmentDto>())
                .Where(x => !string.IsNullOrWhiteSpace(x.ContentBase64))
                .Select<MailAttachmentDto, Attachment>(x => new FileAttachment
                {
                    OdataType = "#microsoft.graph.fileAttachment",
                    Name = x.FileName,
                    ContentType = x.ContentType,
                    ContentBytes = Convert.FromBase64String(x.ContentBase64),
                    ContentId = x.ContentId,
                    IsInline = x.IsInline
                })
                .ToList();

            var message = new Message
            {
                Subject = subject,
                Body = new ItemBody
                {
                    ContentType = BodyType.Html,
                    Content = body
                },
                ToRecipients =
                [
                    new Recipient
                    {
                        EmailAddress = new EmailAddress { Address = recipient }
                    }
                ],
                Attachments = attachments
            };

            try
            {
                await graphClient.Users[_options.SenderAddress]
                    .SendMail
                    .PostAsync(
                        new Microsoft.Graph.Users.Item.SendMail.SendMailPostRequestBody
                        {
                            Message = message,
                            SaveToSentItems = _options.SaveToSentItems
                        },
                        cancellationToken: cancellationToken);

                sentCount++;
                _logger.LogInformation("Microsoft Graph email sent to {Recipient} using template {Template}", recipient, request.TemplateName);
            }
            catch (Exception ex)
            {
                failedRecipients.Add(recipient);
                _logger.LogError(ex, "Failed to send Microsoft Graph email to {Recipient} using template {Template}", recipient, request.TemplateName);
            }
        }

        if (sentCount == 0)
        {
            throw new UserFriendlyException("Unable to send mail to recipients. Please verify recipient addresses and mail configuration.");
        }

        if (failedRecipients.Count > 0)
        {
            _logger.LogWarning(
                "Mail sent to {SentCount} recipients, but failed for {FailedCount}. Failed recipients: {Recipients}",
                sentCount,
                failedRecipients.Count,
                string.Join(", ", failedRecipients));
        }
    }

    private void ValidateOptions()
    {
        static bool IsMissing(string? value) =>
            string.IsNullOrWhiteSpace(value) ||
            value.Contains("__SET_VIA", StringComparison.OrdinalIgnoreCase);

        if (IsMissing(_options.TenantId) ||
            IsMissing(_options.ClientId) ||
            IsMissing(_options.ClientSecret) ||
            IsMissing(_options.SenderAddress))
        {
            throw new UserFriendlyException(
                "Mail sending is not configured. Set MicrosoftGraph TenantId, ClientId, ClientSecret, and SenderAddress as environment variables or app settings.");
        }
    }

    private static IEnumerable<string> GetRecipients(MailRequestDto request)
    {
        var recipients = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(request.Recipient))
        {
            recipients.Add(request.Recipient.Trim());
        }

        foreach (var recipient in request.Recipients ?? Array.Empty<string>())
        {
            if (!string.IsNullOrWhiteSpace(recipient))
            {
                recipients.Add(recipient.Trim());
            }
        }

        if (recipients.Count == 0)
        {
            throw new ArgumentException("At least one recipient is required.");
        }

        return recipients;
    }

    private static bool IsValidEmail(string email)
    {
        try
        {
            _ = new System.Net.Mail.MailAddress(email);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
