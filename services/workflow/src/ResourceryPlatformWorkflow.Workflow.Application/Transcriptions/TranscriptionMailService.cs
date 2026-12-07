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

    public async Task SendRoundOffAsync(IReadOnlyCollection<TranscriptionDistribution> recipients)
    {
        var emails = recipients
            .Where(x => x.ReceivesCompletionNotification && !string.IsNullOrWhiteSpace(x.Email))
            .Select(x => x.Email.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (emails.Length == 0)
            throw new Volo.Abp.UserFriendlyException("No valid email address was found for the distribution group.");

        await SendRoundOffMailAsync(emails);
    }

    private async Task SendMailAsync(string[] emails, Transcription transcription, params string[] attachments)
    {
        var baseUrl = GetMailingBaseUrl();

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
            _logger.LogWarning(ex, "Unable to download the Round Off footer image. Url={Url}", footerImageUrl);
        }

        var payload = new
        {
            recipients = emails,
            templateName = "TranscriptionRoundOff",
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
        var response = await client.PostAsJsonAsync(baseUrl + "/api/mailing/mail/send", payload);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            _logger.LogError("Failed to send transcription completion mail. Status={Status}, Body={Body}", (int)response.StatusCode, body);
            throw new Volo.Abp.UserFriendlyException("Unable to send transcription mail.");
        }
    }

    private async Task SendRoundOffMailAsync(string[] emails)
    {
        var baseUrl = GetMailingBaseUrl();

        var footerImageUrl = _configuration["Transcription:FooterImageUrl"]?.Trim()
            ?? "http://smartserve.ecowas.int/assets/images/logo/smartServeFooter.png";

        var attachmentDtos = new List<object>();

        try
        {
            using var imageClient = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            var imageBytes = await imageClient.GetByteArrayAsync(footerImageUrl);
            attachmentDtos.Add(new
            {
                fileName = "smartserve-footer.png",
                contentType = "image/png",
                contentBase64 = Convert.ToBase64String(imageBytes),
                contentId = "smartserve-footer",
                isInline = true
            });
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogWarning(ex, "Unable to download the Round Off footer image. Url={Url}", footerImageUrl);
        }

        var payload = new
        {
            recipients = emails,
            templateName = "TranscriptionRoundOff",
            subject = "Programme Round-Up",
            model = new Dictionary<string, string>
            {
                ["displayName"] = "Directors",
                ["title"] = "Programme Round-Up",
                ["transcriptionLink"] = "http://smartserve.ecowas.int/transcribe/list",
                ["footerImageUrl"] = footerImageUrl
            },
            attachments = attachmentDtos
        };

        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
        var response = await client.PostAsJsonAsync(baseUrl + "/api/mailing/mail/send", payload);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            _logger.LogError("Failed to send Round Off mail. Status={Status}, Body={Body}", (int)response.StatusCode, body);
            throw new Volo.Abp.UserFriendlyException("Unable to send Round Off mail.");
        }
    }

    public async Task<string> PreviewRoundOffAsync(Transcription transcription)
    {
        var baseUrl = GetMailingBaseUrl();
        var footerImageUrl = GetFooterImageUrl();
        var payload = CreateRoundOffPayload(emails: Array.Empty<string>(), transcription, footerImageUrl);

        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
        var response = await client.PostAsJsonAsync(baseUrl + "/api/mailing/mail/preview", payload);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            _logger.LogError("Failed to preview Round Off mail. Status={Status}, Body={Body}", (int)response.StatusCode, body);
            throw new Volo.Abp.UserFriendlyException("Unable to preview Round Off mail.");
        }

        var html = await response.Content.ReadAsStringAsync();
        return html.Replace("cid:smartserve-footer", footerImageUrl);
    }

    public async Task<string> PreviewRoundOffTemplateAsync()
    {
        var baseUrl = GetMailingBaseUrl();
        var footerImageUrl = GetFooterImageUrl();
        var payload = new
        {
            recipients = Array.Empty<string>(),
            templateName = "TranscriptionRoundOff",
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
        var response = await client.PostAsJsonAsync(baseUrl + "/api/mailing/mail/preview", payload);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            _logger.LogError("Failed to preview Round Off template. Status={Status}, Body={Body}", (int)response.StatusCode, body);
            throw new Volo.Abp.UserFriendlyException("Unable to preview Round Off template.");
        }

        var html = await response.Content.ReadAsStringAsync();
        return html.Replace("cid:smartserve-footer", footerImageUrl);
    }

    public async Task RoundOffAsync(Transcription transcription, IReadOnlyCollection<TranscriptionDistribution> recipients)
    {
        var emails = recipients
            .Where(x => !string.IsNullOrWhiteSpace(x.Email))
            .Select(x => x.Email.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (emails.Length == 0)
            throw new Volo.Abp.UserFriendlyException("No valid email address was found for the selected recipients.");

        var footerImageUrl = GetFooterImageUrl();
        var attachmentDtos = await CreateFooterAttachmentAsync(footerImageUrl);
        await SendRoundOffPayloadAsync(emails, CreateRoundOffPayload(emails, transcription, footerImageUrl, attachmentDtos));
    }

    private async Task SendRoundOffPayloadAsync(string[] emails, object payload)
    {
        var baseUrl = GetMailingBaseUrl();
        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(2) };
        var response = await client.PostAsJsonAsync(baseUrl + "/api/mailing/mail/send", payload);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            _logger.LogError("Failed to send transcription Round Off mail. Status={Status}, Body={Body}", (int)response.StatusCode, body);
            throw new Volo.Abp.UserFriendlyException("Unable to send Round Off mail.");
        }
    }

    private string GetMailingBaseUrl()
    {
        var candidates = new[]
        {
            _configuration["Services:Mailing:BaseUrl"],
            _configuration["RemoteServices:Mailing:BaseUrl"],
            _configuration["RemoteServices:MailingService:BaseUrl"],
            "http://api.smartserve.ecowas.int",
            _configuration["RemoteServices:Default:BaseUrl"],
            "http://localhost:7005"
        };

        foreach (var candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate))
            {
                return candidate.TrimEnd('/');
            }
        }

        return "http://localhost:7005";
    }

    private string GetFooterImageUrl() =>
        _configuration["Transcription:FooterImageUrl"]?.Trim()
        ?? "http://smartserve.ecowas.int/assets/images/logo/smartServeFooter.png";

    private object CreateRoundOffPayload(string[] emails, Transcription transcription, string footerImageUrl, List<object> attachments = null) => new
    {
        recipients = emails,
        templateName = "TranscriptionRoundOff",
        subject = $"Programme Round-Up: {BuildDisplayTitle(transcription)}",
        model = new Dictionary<string, string>
        {
            ["displayName"] = "Directors",
            ["title"] = BuildDisplayTitle(transcription),
            ["transcriptionLink"] = $"http://smartserve.ecowas.int/transcribe/view/{transcription.Id}",
            ["footerImageUrl"] = footerImageUrl
        },
        attachments = attachments ?? new List<object>()
    };

    private async Task<List<object>> CreateFooterAttachmentAsync(string footerImageUrl)
    {
        var attachments = new List<object>();
        try
        {
            using var imageClient = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            var imageBytes = await imageClient.GetByteArrayAsync(footerImageUrl);
            if (imageBytes.Length > 0)
            {
                attachments.Add(new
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
            _logger.LogWarning(ex, "Unable to download the Round Off footer image. Url={Url}", footerImageUrl);
        }
        return attachments;
    }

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
