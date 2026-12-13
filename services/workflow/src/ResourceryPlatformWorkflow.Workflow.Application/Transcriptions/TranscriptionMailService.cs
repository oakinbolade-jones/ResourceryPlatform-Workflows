using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using QuestPDF.Fluent;
using Volo.Abp.DependencyInjection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ResourceryPlatformWorkflow.Workflow.Transcriptions;

public class TranscriptionMailService : ITranscriptionMailService, ITransientDependency
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<TranscriptionMailService> _logger;

    private sealed record MailingCallResult(bool IsSuccess, string ResponseBody, string RequestUrl, int StatusCode, string Error);

    public TranscriptionMailService(IConfiguration configuration, ILogger<TranscriptionMailService> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public async Task ShareAsync(Transcription transcription, IReadOnlyCollection<TranscriptionDistribution> recipients)
    {
        var emails = recipients
            .Where(x => !string.IsNullOrWhiteSpace(x.Email))
            .Select(x => x.Email.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (emails.Length == 0)
        {
            throw new Volo.Abp.UserFriendlyException("No valid email address was found for the selected recipients.");
        }

        var root = _configuration["Transcription:CompletedOutputPath"]?.Trim();
        if (string.IsNullOrWhiteSpace(root)) root = @"C:\RecordedVideos\completed-transcriptions";

        var directory = Path.Combine(root, transcription.Id.ToString("N"));
        Directory.CreateDirectory(directory);

        var text = ExtractTranscriptText(transcription.Transcript);

        var baseName = BuildDocumentBaseName(transcription);
        var txtPath = Path.Combine(directory, baseName + ".txt");
        var docxPath = Path.Combine(directory, baseName + ".docx");
        var pdfPath = Path.Combine(directory, baseName + ".pdf");

        await File.WriteAllTextAsync(txtPath, text ?? string.Empty, Encoding.UTF8);

        await CreateDocxAsync(docxPath, text ?? string.Empty);
        await CreatePdfAsync(pdfPath, text ?? string.Empty);

        await SendMailAsync(emails, transcription, docxPath, pdfPath);
    }

    public async Task SendRoundUpAsync(IReadOnlyCollection<TranscriptionDistribution> recipients)
    {
        var emails = recipients
            .Where(x => x.ReceivesCompletionNotification && !string.IsNullOrWhiteSpace(x.Email))
            .Select(x => x.Email.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (emails.Length == 0)
            throw new Volo.Abp.UserFriendlyException("No valid email address was found for the distribution group.");

        await SendRoundUpMailAsync(emails);
    }

    private async Task SendMailAsync(string[] emails, Transcription transcription, params string[] attachments)
    {
        var attachmentDtos = new List<object>();
        foreach (var attachmentPath in attachments)
        {
            attachmentDtos.Add(new
            {
                fileName = Path.GetFileName(attachmentPath),
                contentType = attachmentPath.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)
                    ? "application/pdf"
                    : "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                contentBase64 = Convert.ToBase64String(await File.ReadAllBytesAsync(attachmentPath)),
                contentId = (string)null,
                isInline = false
            });
        }

        var footerImageUrl = _configuration["Transcription:FooterImageUrl"]?.Trim()
            ?? "http://smartserve.ecowas.int/assets/images/logo/smartServeFooter.png";

        try
        {
            using var imageClient = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            var imageBytes = await imageClient.GetByteArrayAsync(footerImageUrl);

            if (imageBytes.Length > 0)
            {
                attachmentDtos.Add(new
                {
                    fileName = "smartserve-footer.png",
                    contentType = "image/png",
                    contentBase64 = Convert.ToBase64String(imageBytes),
                    contentId = "smartserve-footer",
                    isInline = true
                });
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(ex, "Unable to download the Round-Up footer image. Url={Url}", footerImageUrl);
        }

        var payload = new
        {
            recipients = emails,
            templateName = "TranscriptionRoundUp",
            subject = $"Transcription completed: {transcription.Title}",
            model = new Dictionary<string, string>
            {
                ["Title"] = transcription.Title,
                ["title"] = transcription.Title,
                ["Description"] = transcription.Description,
                ["Language"] = transcription.Language,
                ["Status"] = transcription.Status,
                ["displayName"] = "Recipient",
                ["transcriptionLink"] = $"http://smartserve.ecowas.int/transcribe/view/{transcription.Id}",
                ["footerImageUrl"] = _configuration["Transcription:FooterImageUrl"]?.Trim()
                    ?? "http://smartserve.ecowas.int/assets/images/logo/smartServeFooter.png",
            },
            attachments = attachmentDtos
        };

        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
        var result = await PostToMailingWithFallbackAsync(client, "/api/mailing/mail/send", payload);
        if (!result.IsSuccess)
        {
            var remoteMessage = ExtractRemoteErrorMessage(result.ResponseBody);
            _logger.LogError(
                "Failed to send transcription completion mail. Url={Url}, Status={Status}, Body={Body}, Error={Error}",
                result.RequestUrl,
                result.StatusCode,
                result.ResponseBody,
                result.Error);
            throw new Volo.Abp.UserFriendlyException(
                string.IsNullOrWhiteSpace(remoteMessage)
                    ? "Unable to send transcription mail."
                    : remoteMessage);
        }
    }

    private async Task SendRoundUpMailAsync(string[] emails)
    {
        var footerImageUrl = GetFooterImageUrl();

        var payload = new
        {
            recipients = emails,
            templateName = "TranscriptionRoundUp",
            subject = "Programme Round-Up",
            model = new Dictionary<string, string>
            {
                ["displayName"] = "Directors",
                ["title"] = "Programme Round-Up",
                ["transcriptionLink"] = "http://smartserve.ecowas.int/transcribe/list",
                ["footerImageUrl"] = footerImageUrl
            },
            attachments = new List<object>()
        };

        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
        var result = await PostToMailingWithFallbackAsync(client, "/api/mailing/mail/send", payload);
        if (!result.IsSuccess)
        {
            var remoteMessage = ExtractRemoteErrorMessage(result.ResponseBody);
            _logger.LogError(
                "Failed to send Round-Up mail. Url={Url}, Status={Status}, Body={Body}, Error={Error}",
                result.RequestUrl,
                result.StatusCode,
                result.ResponseBody,
                result.Error);
            throw new Volo.Abp.UserFriendlyException(
                string.IsNullOrWhiteSpace(remoteMessage)
                    ? "Unable to send Round-Up mail."
                    : remoteMessage);
        }
    }

    public async Task<string> PreviewRoundUpAsync(Transcription transcription)
    {
        var footerImageUrl = GetFooterImageUrl();
        var payload = CreateRoundUpPayload(emails: Array.Empty<string>(), transcription, footerImageUrl);

        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
        var result = await PostToMailingWithFallbackAsync(client, "/api/mailing/mail/preview", payload);
        if (!result.IsSuccess)
        {
            var remoteMessage = ExtractRemoteErrorMessage(result.ResponseBody);
            _logger.LogError(
                "Failed to preview Round-Up mail. Url={Url}, Status={Status}, Body={Body}, Error={Error}",
                result.RequestUrl,
                result.StatusCode,
                result.ResponseBody,
                result.Error);
            throw new Volo.Abp.UserFriendlyException(
                string.IsNullOrWhiteSpace(remoteMessage)
                    ? "Unable to preview Round-Up mail."
                    : remoteMessage);
        }

        var html = result.ResponseBody;
        return html.Replace("cid:smartserve-footer", footerImageUrl);
    }

    public async Task<string> PreviewRoundUpTemplateAsync()
    {
        var footerImageUrl = GetFooterImageUrl();
        var payload = new
        {
            recipients = Array.Empty<string>(),
            templateName = "TranscriptionRoundUp",
            subject = "Programme Round-Up",
            model = new Dictionary<string, string>
            {
                ["displayName"] = "Directors",
                ["title"] = "Programme Round-Up",
                ["transcriptionLink"] = "http://smartserve.ecowas.int/transcribe/list",
                ["footerImageUrl"] = footerImageUrl
            },
            attachments = new List<object>()
        };

        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
        var result = await PostToMailingWithFallbackAsync(client, "/api/mailing/mail/preview", payload);
        if (!result.IsSuccess)
        {
            var remoteMessage = ExtractRemoteErrorMessage(result.ResponseBody);
            _logger.LogError(
                "Failed to preview Round-Up template. Url={Url}, Status={Status}, Body={Body}, Error={Error}",
                result.RequestUrl,
                result.StatusCode,
                result.ResponseBody,
                result.Error);
            throw new Volo.Abp.UserFriendlyException(
                string.IsNullOrWhiteSpace(remoteMessage)
                    ? $"Unable to preview Round-Up template. Last endpoint: {result.RequestUrl}"
                    : remoteMessage);
        }

        var html = result.ResponseBody;
        return html.Replace("cid:smartserve-footer", footerImageUrl);
    }

    public async Task RoundUpAsync(Transcription transcription, IReadOnlyCollection<TranscriptionDistribution> recipients)
    {
        var emails = recipients
            .Where(x => !string.IsNullOrWhiteSpace(x.Email))
            .Select(x => x.Email.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (emails.Length == 0)
            throw new Volo.Abp.UserFriendlyException("No valid email address was found for the selected recipients.");

        var footerImageUrl = GetFooterImageUrl();
        await SendRoundUpPayloadAsync(emails, CreateRoundUpPayload(emails, transcription, footerImageUrl));
    }

    private async Task SendRoundUpPayloadAsync(string[] emails, object payload)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
        var result = await PostToMailingWithFallbackAsync(client, "/api/mailing/mail/send", payload);
        if (!result.IsSuccess)
        {
            var remoteMessage = ExtractRemoteErrorMessage(result.ResponseBody);
            _logger.LogError(
                "Failed to send transcription Round-Up mail. Url={Url}, Status={Status}, Body={Body}, Error={Error}",
                result.RequestUrl,
                result.StatusCode,
                result.ResponseBody,
                result.Error);
            throw new Volo.Abp.UserFriendlyException(
                string.IsNullOrWhiteSpace(remoteMessage)
                    ? "Unable to send Round-Up mail."
                    : remoteMessage);
        }
    }

    private static string ExtractRemoteErrorMessage(string responseBody)
    {
        if (string.IsNullOrWhiteSpace(responseBody))
        {
            return string.Empty;
        }

        try
        {
            using var doc = JsonDocument.Parse(responseBody);
            if (doc.RootElement.TryGetProperty("error", out var errorElement))
            {
                if (errorElement.ValueKind == JsonValueKind.Object &&
                    errorElement.TryGetProperty("message", out var messageElement) &&
                    messageElement.ValueKind == JsonValueKind.String)
                {
                    return messageElement.GetString() ?? string.Empty;
                }

                if (errorElement.ValueKind == JsonValueKind.String)
                {
                    return errorElement.GetString() ?? string.Empty;
                }
            }

            if (doc.RootElement.TryGetProperty("message", out var rootMessageElement) &&
                rootMessageElement.ValueKind == JsonValueKind.String)
            {
                return rootMessageElement.GetString() ?? string.Empty;
            }
        }
        catch (JsonException)
        {
        }

        return string.Empty;
    }

    private string[] GetMailingBaseUrls()
    {
        var candidates = new[]
        {
            _configuration["Services:Mailing:BaseUrl"],
            _configuration["RemoteServices:MailingService:BaseUrl"],
            _configuration["RemoteServices:Mailing:BaseUrl"],
            _configuration["RemoteServices:Default:BaseUrl"],
            "https://localhost:7005",
            "http://localhost:7005",
            "http://api.smartserve.ecowas.int"
        };

        return candidates
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!.TrimEnd('/'))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private async Task<MailingCallResult> PostToMailingWithFallbackAsync(HttpClient client, string route, object payload)
    {
        var hasFailure = false;
        var lastFailure = new MailingCallResult(false, string.Empty, string.Empty, 0, string.Empty);

        foreach (var baseUrl in GetMailingBaseUrls())
        {
            var requestUrl = baseUrl + route;
            try
            {
                using var response = await client.PostAsJsonAsync(requestUrl, payload);
                var responseBody = await response.Content.ReadAsStringAsync();
                if (response.IsSuccessStatusCode)
                {
                    return new MailingCallResult(
                        IsSuccess: true,
                        ResponseBody: responseBody,
                        RequestUrl: requestUrl,
                        StatusCode: (int)response.StatusCode,
                        Error: string.Empty);
                }

                lastFailure = new MailingCallResult(
                    IsSuccess: false,
                    ResponseBody: responseBody,
                    RequestUrl: requestUrl,
                    StatusCode: (int)response.StatusCode,
                    Error: string.Empty);
                hasFailure = true;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                lastFailure = new MailingCallResult(
                    IsSuccess: false,
                    ResponseBody: string.Empty,
                    RequestUrl: requestUrl,
                    StatusCode: 0,
                    Error: ex.Message);
                hasFailure = true;
            }
        }

        return hasFailure ? lastFailure : new MailingCallResult(
            IsSuccess: false,
            ResponseBody: string.Empty,
            RequestUrl: "(no mailing endpoint configured)",
            StatusCode: 0,
            Error: "No candidate mailing endpoint was configured.");
    }

    private string GetFooterImageUrl() =>
        _configuration["Transcription:FooterImageUrl"]?.Trim()
        ?? "http://smartserve.ecowas.int/assets/images/logo/smartServeFooter.png";

    private object CreateRoundUpPayload(string[] emails, Transcription transcription, string footerImageUrl) => new
    {
        recipients = emails,
        templateName = "TranscriptionRoundUp",
        subject = $"Programme Round-Up: {BuildDisplayTitle(transcription)}",
        model = new Dictionary<string, string>
        {
            ["displayName"] = "Directors",
            ["title"] = BuildDisplayTitle(transcription),
            ["transcriptionLink"] = $"http://smartserve.ecowas.int/transcribe/view/{transcription.Id}",
            ["footerImageUrl"] = footerImageUrl
        },
        attachments = new List<object>()
    };

    private static Task CreateDocxAsync(string path, string text)
    {
        using var stream = File.Create(path);
        using var document = DocumentFormat.OpenXml.Packaging.WordprocessingDocument.Create(stream, DocumentFormat.OpenXml.WordprocessingDocumentType.Document, true);
        var mainPart = document.AddMainDocumentPart();
        mainPart.Document = new DocumentFormat.OpenXml.Wordprocessing.Document();
        var body = new DocumentFormat.OpenXml.Wordprocessing.Body();
        foreach (var line in NormalizeLineEndings(text).Split('\n'))
        {
            var paragraph = new DocumentFormat.OpenXml.Wordprocessing.Paragraph();
            var textElement = new DocumentFormat.OpenXml.Wordprocessing.Text(line)
            {
                Space = DocumentFormat.OpenXml.SpaceProcessingModeValues.Preserve
            };
            paragraph.AppendChild(new DocumentFormat.OpenXml.Wordprocessing.Run(textElement));
            body.AppendChild(paragraph);
        }
        mainPart.Document.AppendChild(body);
        mainPart.Document.Save();
        return Task.CompletedTask;
    }

    private static Task CreatePdfAsync(string path, string text)
    {
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
        QuestPDF.Fluent.Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(QuestPDF.Helpers.PageSizes.A4);
                page.Margin(30);
                page.Content().Column(column =>
                {
                    foreach (var line in NormalizeLineEndings(text).Split('\n'))
                        column.Item().Text(line);
                });
            });
        }).GeneratePdf(path);
        return Task.CompletedTask;
    }

    private static string SafeFileName(string value)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = value.Select(c => invalid.Contains(c) ? '_' : c).ToArray();
        return new string(chars).Trim().TrimEnd('.');
    }

    private static string NormalizeLineEndings(string text)
    {
        return Regex.Replace(text, @"\r\n|\r|\n", "\n");
    }

    private static string ExtractTranscriptText(string transcript)
    {
        if (string.IsNullOrWhiteSpace(transcript)) return string.Empty;

        var text = transcript.Trim();

        try
        {
            using var document = JsonDocument.Parse(text);
            var extracted = ExtractTranscriptProperty(document.RootElement);
            if (!string.IsNullOrWhiteSpace(extracted)) text = extracted;
        }
        catch (JsonException)
        {
        }

        text = DecodeUnicodeEscapes(text);
        text = text.Replace(@"\r\n", "\n")
                   .Replace(@"\n", "\n")
                   .Replace(@"\r", "\n")
                   .Replace(@"\t", "\t");
        text = NormalizeLineEndings(text).Trim();
        return text;
    }

    private static string DecodeUnicodeEscapes(string text)
    {
        return Regex.Replace(text, @"\\u([0-9a-fA-F]{4})", match =>
        {
            var value = Convert.ToUInt16(match.Groups[1].Value, 16);
            return char.ConvertFromUtf32(value);
        });
    }

    private static string ExtractTranscriptProperty(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.String)
            return element.GetString() ?? string.Empty;

        if (element.ValueKind == JsonValueKind.Object)
        {
            if (element.TryGetProperty("transcript", out var transcript) && transcript.ValueKind == JsonValueKind.String)
                return transcript.GetString() ?? string.Empty;

            if (element.TryGetProperty("result", out var result) && result.ValueKind == JsonValueKind.Object)
            {
                var resultText = ExtractTranscriptProperty(result);
                if (!string.IsNullOrWhiteSpace(resultText)) return resultText;
            }

            if (element.TryGetProperty("results", out var results) && results.ValueKind == JsonValueKind.Array)
            {
                foreach (var arrayResult in results.EnumerateArray())
                {
                    var resultText = ExtractTranscriptProperty(arrayResult);
                    if (!string.IsNullOrWhiteSpace(resultText)) return resultText;
                }
            }
        }

        return string.Empty;
    }

    private static string BuildDocumentBaseName(Transcription transcription)
    {
        var date = transcription.DateOfTranscription == default
            ? transcription.CreationTime
            : transcription.DateOfTranscription;

        var title = string.IsNullOrWhiteSpace(transcription.Title)
            ? "Transcription"
            : transcription.Title.Trim();

        title = Regex.Replace(title, @"\s+", "-");
        title = Regex.Replace(title, @"[^\p{L}\p{N}-]+", "-");
        title = Regex.Replace(title, "-+", "-").Trim('-');

        if (string.IsNullOrWhiteSpace(title)) title = "Transcription";

        return $"{date:yyyyMMdd}_{SafeFileName(title)}";
    }

    private static string BuildDisplayTitle(Transcription transcription) =>
        string.IsNullOrWhiteSpace(transcription.Title) ? "Transcription" : transcription.Title.Trim();
}
