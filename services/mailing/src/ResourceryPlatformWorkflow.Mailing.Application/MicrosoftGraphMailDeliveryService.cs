using System;
using System.Linq;
using Azure.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Graph;
using Microsoft.Graph.Models;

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

        foreach (var recipient in recipients)
        {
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

            await graphClient.Users[_options.SenderAddress]
                .SendMail
                .PostAsync(
                    new Microsoft.Graph.Users.Item.SendMail.SendMailPostRequestBody
                    {
                        Message = message,
                        SaveToSentItems = _options.SaveToSentItems
                    },
                    cancellationToken: cancellationToken);

            _logger.LogInformation("Microsoft Graph email sent to {Recipient} using template {Template}", recipient, request.TemplateName);
        }
    }

    private void ValidateOptions()
    {
        if (string.IsNullOrWhiteSpace(_options.TenantId) ||
            string.IsNullOrWhiteSpace(_options.ClientId) ||
            string.IsNullOrWhiteSpace(_options.ClientSecret) ||
            string.IsNullOrWhiteSpace(_options.SenderAddress))
        {
            throw new InvalidOperationException(
                "Microsoft Graph mail is not configured. Set MicrosoftGraph:TenantId, MicrosoftGraph:ClientId, MicrosoftGraph:ClientSecret, and MicrosoftGraph:SenderAddress.");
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
}
