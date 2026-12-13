using System;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ResourceryPlatformWorkflow.Workflow.Translations;

namespace ResourceryPlatformWorkflow.Workflow.Translations;

public class AzureTranslatorService : ITranslationService
{
    private readonly HttpClient _httpClient;
    private readonly AzureTranslatorOptions _options;
    private readonly ILogger<AzureTranslatorService> _logger;

    public AzureTranslatorService(
        HttpClient httpClient,
        IOptions<AzureTranslatorOptions> options,
        ILogger<AzureTranslatorService> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<string> TranslateAsync(
        string text,
        string targetLanguage,
        string? sourceLanguage = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("Text is required.");

        if (string.IsNullOrWhiteSpace(targetLanguage))
            throw new ArgumentException("Target language is required.");

        if (string.IsNullOrWhiteSpace(_options.Key))
        {
            throw new InvalidOperationException(
                "Azure:Translator:Key is not configured. Set AZURE__TRANSLATOR__KEY, AZURE__TRANSLATOR__KEY1, or AZURE__TRANSLATOR__KEY2."
            );
        }

        var route = $"translate?api-version=3.0&to={Uri.EscapeDataString(targetLanguage)}";

        if (!string.IsNullOrWhiteSpace(sourceLanguage))
        {
            route += $"&from={Uri.EscapeDataString(sourceLanguage)}";
        }

        var configuredBatchCharacters = _options.MaxBatchCharacters > 0
            ? _options.MaxBatchCharacters
            : 4000;
        var configuredBatchSize = _options.MaxBatchSize > 0
            ? _options.MaxBatchSize
            : 5;

        var maxBatchCharacters = Math.Min(configuredBatchCharacters, 4000);
        var maxBatchSize = Math.Min(configuredBatchSize, 5);

        var batches = SplitText(text, maxBatchCharacters, maxBatchSize);

        var translatedParts = new System.Collections.Generic.List<string>();

        foreach (var batch in batches)
        {
            var requestBody = batch.Select(part => new { Text = part }).ToArray();

            using var request = new HttpRequestMessage(HttpMethod.Post, route);
            request.Headers.Add("Ocp-Apim-Subscription-Key", _options.Key);

            if (!string.IsNullOrWhiteSpace(_options.Region))
            {
                request.Headers.Add("Ocp-Apim-Subscription-Region", _options.Region);
            }

            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Content = JsonContent.Create(requestBody);

            try
            {
                using var response = await _httpClient.SendAsync(request, cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
                    _logger.LogError(
                        "Azure Translator returned {StatusCode} for language {Language}. Response: {Response}",
                        (int)response.StatusCode,
                        targetLanguage,
                        responseBody);

                    throw new HttpRequestException(
                        $"Azure Translator returned {(int)response.StatusCode} ({response.ReasonPhrase}).",
                        null,
                        response.StatusCode);
                }

                var result = await response.Content.ReadFromJsonAsync<AzureTranslationResponse[]>(
                    cancellationToken: cancellationToken);

                foreach (var item in result ?? Array.Empty<AzureTranslationResponse>())
                {
                    translatedParts.Add(item.Translations?.FirstOrDefault()?.Text ?? string.Empty);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex,
                    "Azure translation failed for language {Language}",
                    targetLanguage);
                throw;
            }
        }

        return string.Concat(translatedParts);
    }

    private static System.Collections.Generic.IEnumerable<string[]> SplitText(
        string text,
        int maxCharacters,
        int maxBatchSize)
    {
        var parts = new System.Collections.Generic.List<string>();
        var remaining = text;

        while (remaining.Length > 0)
        {
            if (remaining.Length <= maxCharacters)
            {
                parts.Add(remaining);
                break;
            }

            var splitAt = remaining.LastIndexOfAny(new[] { '.', '!', '?', '\n', '\r', ';', ' ' },
                maxCharacters - 1);
            if (splitAt < maxCharacters / 2)
            {
                splitAt = maxCharacters;
            }
            else
            {
                splitAt++;
            }

            parts.Add(remaining[..splitAt]);
            remaining = remaining[splitAt..];
        }

        for (var index = 0; index < parts.Count; index += maxBatchSize)
        {
            yield return parts.Skip(index).Take(maxBatchSize).ToArray();
        }
    }

    private class AzureTranslationResponse
    {
        [JsonPropertyName("translations")]
        public AzureTranslationItem[]? Translations { get; set; }
    }

    private class AzureTranslationItem
    {
        [JsonPropertyName("text")]
        public string Text { get; set; } = string.Empty;
    }
}
