using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ResourceryPlatformWorkflow.Workflow.Summarization.Dtos;
using System.Linq;
using System.Net;

namespace ResourceryPlatformWorkflow.Workflow.Summarization;

public class AzureOpenAIReportService : IReportGenerationService
{
    private readonly HttpClient _httpClient;
    private readonly AzureOpenAIReportOptions _options;
    private readonly ILogger<AzureOpenAIReportService> _logger;

    public AzureOpenAIReportService(
        HttpClient httpClient,
        IOptions<AzureOpenAIReportOptions> options,
        ILogger<AzureOpenAIReportService> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<GenerateReportResultDto> GenerateAsync(
        GenerateReportInputDto input,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(_options.Endpoint))
        {
            throw new InvalidOperationException("Azure OpenAI report endpoint is not configured. Set AZURE__OPENAI__REPORT__ENDPOINT.");
        }

        if (string.IsNullOrWhiteSpace(_options.Key))
        {
            throw new InvalidOperationException("Azure OpenAI report key is not configured. Set AZURE__OPENAI__REPORT__KEY.");
        }

        if (string.IsNullOrWhiteSpace(_options.Deployment))
        {
            throw new InvalidOperationException("Azure OpenAI report deployment is not configured. Set AZURE__OPENAI__REPORT__DEPLOYMENT.");
        }

        var transcript = (input.Transcript ?? string.Empty).Trim();
        if (transcript.Length == 0)
        {
            throw new ArgumentException("Transcript text is required.", nameof(input));
        }

        var transcriptLimit = _options.MaxTranscriptCharacters;
        var sampleLimit = _options.MaxSampleCharactersPerFile;

        if (transcriptLimit > 0 && transcript.Length > transcriptLimit)
        {
            transcript = transcript[..transcriptLimit];
        }

        var sampleSections = new StringBuilder();
        foreach (var sample in input.SampleFiles ?? new List<ReportSampleFileDto>())
        {
            var sampleText = (sample.ExtractedText ?? string.Empty).Trim();
            if (sampleText.Length == 0) continue;

            if (sampleLimit > 0 && sampleText.Length > sampleLimit)
            {
                sampleText = sampleText[..sampleLimit];
            }

            sampleSections.AppendLine("<sample-file>");
            sampleSections.AppendLine($"File name: {sample.FileName}");
            sampleSections.AppendLine(sampleText);
            sampleSections.AppendLine("</sample-file>");
        }

        var language = string.IsNullOrWhiteSpace(input.Language) ? "en" : input.Language.Trim();
        var languageName = language switch
        {
            "fr" => "French",
            "pt" => "Portuguese",
            _ => "English",
        };

        var detailInstruction = input.DetailLevel?.Trim().ToLowerInvariant() switch
        {
            "comprehensive" => "Produce a comprehensive report with detailed findings, decisions, action items, responsibilities, dates, risks, dependencies, and supporting evidence.",
            "executive" => "Keep the report concise, but include the key decisions and action items.",
            _ => "Produce a detailed institutional report with sections, evidence, findings, decisions, action items, risks, and recommendations.",
        };

        var systemPrompt = $"You are an institutional meeting-report writer for the ECOWAS SmartServe platform. Write in {languageName}. Use only the transcript and supporting sample files. Preserve factual accuracy and do not invent facts. {detailInstruction}";

        var userPrompt = new StringBuilder();
        userPrompt.AppendLine("Generate the requested report from the following inputs.");
        userPrompt.AppendLine();
        userPrompt.AppendLine("<instructions>");
        userPrompt.AppendLine(string.IsNullOrWhiteSpace(input.Prompt) ? "Create a professional meeting report." : input.Prompt.Trim());
        userPrompt.AppendLine($"Report title: {input.Title}");
        userPrompt.AppendLine($"Report type: {input.ReportType}");
        userPrompt.AppendLine($"Language: {languageName}");
        userPrompt.AppendLine("Format the report as clean HTML using h2, h3, h4, p, ul, ol, table, thead, tbody, tr, th, and td elements. Do not include markdown fences or document-level html/body tags.");
        userPrompt.AppendLine("Include a short executive summary, meeting context, key discussion points, decisions, action items, risks or issues, recommendations, and a conclusion where supported by the transcript.");
        userPrompt.AppendLine("Use tables for action items and decisions when useful. Add bracketed placeholders only when a value cannot be inferred from the inputs.");
        userPrompt.AppendLine("</instructions>");

        if (!string.IsNullOrWhiteSpace(input.Summary))
        {
            userPrompt.AppendLine("<existing-summary>");
            userPrompt.AppendLine(input.Summary.Trim());
            userPrompt.AppendLine("</existing-summary>");
        }

        if (!string.IsNullOrWhiteSpace(input.Translation))
        {
            userPrompt.AppendLine("<existing-translation>");
            userPrompt.AppendLine(input.Translation.Trim());
            userPrompt.AppendLine("</existing-translation>");
        }

        if (sampleSections.Length > 0)
        {
            userPrompt.AppendLine("<supporting-samples>");
            userPrompt.AppendLine(sampleSections.ToString());
            userPrompt.AppendLine("</supporting-samples>");
        }

        userPrompt.AppendLine("<transcript>");
        userPrompt.AppendLine(transcript);
        userPrompt.AppendLine("</transcript>");

        var endpoint = _options.Endpoint.TrimEnd('/');
        var deployment = _options.Deployment.Trim();

        var endpointMarker = "/openai/v1";
        string resourceEndpoint;
        string openAiV1Endpoint;

        if (endpoint.EndsWith(endpointMarker, StringComparison.OrdinalIgnoreCase))
        {
            resourceEndpoint = endpoint[..^endpointMarker.Length].TrimEnd('/');
            openAiV1Endpoint = endpoint;
        }
        else if (endpoint.EndsWith("/openai", StringComparison.OrdinalIgnoreCase))
        {
            resourceEndpoint = endpoint[..^"/openai".Length].TrimEnd('/');
            openAiV1Endpoint = endpoint + "/v1";
        }
        else
        {
            resourceEndpoint = endpoint;
            openAiV1Endpoint = endpoint + "/openai/v1";
        }

        var apiVersions = new[]
        {
            string.IsNullOrWhiteSpace(_options.ApiVersion) ? "2024-10-21" : _options.ApiVersion.Trim(),
            "2024-12-01-preview",
            "2025-01-01-preview",
            "2024-06-01",
            "2024-02-01",
        }.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        var classicPayload = new
        {
            max_tokens = 12000,
            messages = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userPrompt.ToString() }
            }
        };

        var foundryPayload = new
        {
            model = deployment,
            max_completion_tokens = 12000,
            messages = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userPrompt.ToString() }
            }
        };

        var requestRoutes = new List<(string Uri, object Payload)>();

        requestRoutes.Add(($"{openAiV1Endpoint}/chat/completions", foundryPayload));

        foreach (var apiVersion in apiVersions)
        {
            var apiVersionValue = Uri.EscapeDataString(apiVersion);
            requestRoutes.Add(($"{resourceEndpoint}/openai/deployments/{Uri.EscapeDataString(deployment)}/chat/completions?api-version={apiVersionValue}", classicPayload));
        }

        string body = string.Empty;
        HttpStatusCode lastStatus = HttpStatusCode.NotFound;
        var reportSucceeded = false;

        foreach (var route in requestRoutes)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, route.Uri);
            request.Headers.Add("api-key", _options.Key);
            request.Content = JsonContent.Create(route.Payload);

            using var response = await _httpClient.SendAsync(request, cancellationToken);
            body = await response.Content.ReadAsStringAsync(cancellationToken);
            lastStatus = response.StatusCode;

            if (response.IsSuccessStatusCode)
            {
                reportSucceeded = true;
                break;
            }

            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                var retryAfterHint = ResolveRetryAfterHint(response);
                _logger.LogWarning(
                    "Azure OpenAI report generation was rate-limited (429) on route {Route}. Returning fallback report. RetryAfter={RetryAfterHint}. Response={Response}",
                    route.Uri,
                    retryAfterHint,
                    body
                );

                return BuildFallbackReportResult(input, transcript, retryAfterHint);
            }

            if (response.StatusCode != HttpStatusCode.NotFound &&
                response.StatusCode != HttpStatusCode.BadRequest)
            {
                _logger.LogError("Azure OpenAI report generation returned {StatusCode}. Response: {Response}", (int)response.StatusCode, body);
                throw new HttpRequestException($"Azure OpenAI report generation returned {(int)response.StatusCode}.", null, response.StatusCode);
            }

            _logger.LogWarning("Azure OpenAI report route {Route} returned {StatusCode}: {Response}", route.Uri, (int)response.StatusCode, body);
        }

        if (!reportSucceeded)
        {
            var detail = string.IsNullOrWhiteSpace(body) ? string.Empty : $" Response: {body}";
            throw new HttpRequestException($"Azure OpenAI report generation could not find a usable endpoint or deployment. Last status: {(int)lastStatus}.{detail}", null, lastStatus);
        }

        if (body.Length == 0)
        {
            throw new InvalidOperationException("Empty response from Azure OpenAI report generation.");
        }

        using var document = JsonDocument.Parse(body);
        var content = document.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString() ?? string.Empty;

        content = content.Trim();
        if (content.StartsWith("```html", StringComparison.OrdinalIgnoreCase))
        {
            content = content[7..].TrimStart();
        }
        if (content.StartsWith("```", StringComparison.OrdinalIgnoreCase))
        {
            content = content[3..].TrimStart();
        }
        if (content.EndsWith("```", StringComparison.Ordinal))
        {
            content = content[..^3].TrimEnd();
        }

        var reportText = StripHtml(content);
        return new GenerateReportResultDto
        {
            ReportHtml = content,
            ReportText = reportText,
        };
    }

    private static string ResolveRetryAfterHint(HttpResponseMessage response)
    {
        var retryAfterHeader = response.Headers.RetryAfter;
        if (retryAfterHeader == null)
        {
            return "unknown";
        }

        if (retryAfterHeader.Delta.HasValue)
        {
            var seconds = Math.Max(1, (int)Math.Ceiling(retryAfterHeader.Delta.Value.TotalSeconds));
            return $"{seconds}s";
        }

        if (retryAfterHeader.Date.HasValue)
        {
            var delta = retryAfterHeader.Date.Value - DateTimeOffset.UtcNow;
            var seconds = Math.Max(1, (int)Math.Ceiling(delta.TotalSeconds));
            return $"{seconds}s";
        }

        return "unknown";
    }

    private static GenerateReportResultDto BuildFallbackReportResult(
        GenerateReportInputDto input,
        string transcript,
        string retryAfterHint)
    {
        var title = string.IsNullOrWhiteSpace(input.Title) ? "Transcription Report" : input.Title.Trim();
        var reportType = string.IsNullOrWhiteSpace(input.ReportType) ? "Meeting Report" : input.ReportType.Trim();
        var detailLevel = string.IsNullOrWhiteSpace(input.DetailLevel) ? "Detailed" : input.DetailLevel.Trim();
        var language = string.IsNullOrWhiteSpace(input.Language) ? "en" : input.Language.Trim();
        var instructionText = string.IsNullOrWhiteSpace(input.Prompt) ? "Create a professional meeting report." : input.Prompt.Trim();

        var summary = BuildFallbackSummary(transcript, detailLevel);
        var discussionPoints = BuildFallbackDiscussionPoints(transcript);
        var retryLine = retryAfterHint == "unknown"
            ? "The upstream AI service is temporarily rate-limited."
            : $"The upstream AI service is temporarily rate-limited. Retry after approximately {retryAfterHint}.";

        var html = new StringBuilder();
        html.Append("<h2>").Append(WebUtility.HtmlEncode(title)).Append("</h2>");
        html.Append("<p><strong>Report type:</strong> ").Append(WebUtility.HtmlEncode(reportType)).Append("</p>");
        html.Append("<p><strong>Language:</strong> ").Append(WebUtility.HtmlEncode(language)).Append("</p>");
        html.Append("<p><strong>Detail level:</strong> ").Append(WebUtility.HtmlEncode(detailLevel)).Append("</p>");
        html.Append("<p><strong>Prompt instructions:</strong> ").Append(WebUtility.HtmlEncode(instructionText)).Append("</p>");
        html.Append("<p><em>").Append(WebUtility.HtmlEncode(retryLine)).Append(" A deterministic fallback report has been generated from the available transcript text.</em></p>");

        html.Append("<h3>Executive Summary</h3>");
        html.Append("<p>").Append(WebUtility.HtmlEncode(summary)).Append("</p>");

        html.Append("<h3>Key Discussion Points</h3>");
        html.Append("<ul>");
        foreach (var point in discussionPoints)
        {
            html.Append("<li>").Append(WebUtility.HtmlEncode(point)).Append("</li>");
        }
        html.Append("</ul>");

        html.Append("<h3>Action Items</h3>");
        html.Append("<table><thead><tr><th>Action</th><th>Owner</th><th>Due Date</th><th>Status</th></tr></thead><tbody>");
        html.Append("<tr><td>[Capture from transcript review]</td><td>[TBD]</td><td>[TBD]</td><td>Open</td></tr>");
        html.Append("</tbody></table>");

        html.Append("<h3>Conclusion</h3>");
        html.Append("<p>Complete this draft by rerunning AI generation when service limits clear, then validate details against the original transcript.</p>");

        var reportHtml = html.ToString();
        return new GenerateReportResultDto
        {
            ReportHtml = reportHtml,
            ReportText = StripHtml(reportHtml),
        };
    }

    private static string BuildFallbackSummary(string transcript, string detailLevel)
    {
        var normalized = (transcript ?? string.Empty).Trim();
        if (normalized.Length == 0)
        {
            return "No transcript content was available for fallback summarization.";
        }

        var compact = System.Text.RegularExpressions.Regex.Replace(normalized, "\\s+", " ").Trim();
        var maxLength = detailLevel.Equals("executive", StringComparison.OrdinalIgnoreCase) ? 700 : 1300;
        if (compact.Length <= maxLength)
        {
            return compact;
        }

        return compact[..(maxLength - 3)].TrimEnd() + "...";
    }

    private static List<string> BuildFallbackDiscussionPoints(string transcript)
    {
        var points = new List<string>();
        var lines = (transcript ?? string.Empty)
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(8);

        foreach (var line in lines)
        {
            points.Add(line.Length > 220 ? line[..217].TrimEnd() + "..." : line);
        }

        if (points.Count == 0)
        {
            points.Add("No discussion points could be extracted from the transcript.");
        }

        return points;
    }

    private static string StripHtml(string html)
    {
        if (string.IsNullOrWhiteSpace(html)) return string.Empty;
        var text = System.Text.RegularExpressions.Regex.Replace(html, "<br\\s*/?>", "\n", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        text = System.Text.RegularExpressions.Regex.Replace(text, "</(?:p|div|h[1-6]|tr|li|table|ul|ol)>", "\n", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        text = System.Text.RegularExpressions.Regex.Replace(text, "<[^>]+>", " ");
        text = System.Net.WebUtility.HtmlDecode(text);
        text = System.Text.RegularExpressions.Regex.Replace(text, "[ \t]+", " ");
        text = System.Text.RegularExpressions.Regex.Replace(text, @"\n\s*\n", "\n\n");
        return text.Trim();
    }
}
