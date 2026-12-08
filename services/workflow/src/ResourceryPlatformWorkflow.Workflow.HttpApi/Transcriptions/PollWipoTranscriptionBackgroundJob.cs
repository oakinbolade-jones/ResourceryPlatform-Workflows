using System;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Volo.Abp.BackgroundJobs;
using Volo.Abp.DependencyInjection;

namespace ResourceryPlatformWorkflow.Workflow.Transcriptions;

public class PollWipoTranscriptionBackgroundJob(
    IConfiguration configuration,
    IDistributedCache distributedCache,
    ITranscriptionAppService transcriptionAppService,
    ILogger<PollWipoTranscriptionBackgroundJob> logger
) : AsyncBackgroundJob<PollWipoTranscriptionBackgroundJobArgs>, ITransientDependency
{
    private const string DefaultWipoBaseUrl = "http://172.18.25.4:8088/S2T/API/ECOWAS";
    private const string DefaultWipoUsername = "ecowasapis2t";
    private const string DefaultWipoPassword = "ecowasapipwd";
    private const string DefaultOrganizationCode = "ECOWAS";
    private const string PendingPrefix = "workflow:transcription:pending:";
    private const string PollLockPrefix = "workflow:transcription:poll-lock:";
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(12);

    private readonly IConfiguration _configuration = configuration;
    private readonly IDistributedCache _distributedCache = distributedCache;
    private readonly ITranscriptionAppService _transcriptionAppService = transcriptionAppService;
    private readonly ILogger<PollWipoTranscriptionBackgroundJob> _logger = logger;

    private string WipoBaseUrl => (_configuration["Transcription:Wipo:BaseUrl"] ?? DefaultWipoBaseUrl).TrimEnd('/');
    private string WipoUsername => _configuration["Transcription:Wipo:Username"] ?? DefaultWipoUsername;
    private string WipoPassword => _configuration["Transcription:Wipo:Password"] ?? DefaultWipoPassword;
    private string OrganizationCode => _configuration["Transcription:Wipo:OrganizationCode"] ?? DefaultOrganizationCode;

    public override async Task ExecuteAsync(PollWipoTranscriptionBackgroundJobArgs args)
    {
        if (args == null || string.IsNullOrWhiteSpace(args.SourceReferenceId))
        {
            return;
        }

        var sourceReferenceId = args.SourceReferenceId.Trim();
        var language = string.IsNullOrWhiteSpace(args.Language) ? "en" : args.Language.Trim();
        var lockKey = PollLockPrefix + sourceReferenceId;

        var currentLock = await _distributedCache.GetStringAsync(lockKey);
        if (!string.Equals(currentLock, args.LockToken, StringComparison.Ordinal))
        {
            _logger.LogInformation("Skipping duplicate WIPO poller for SourceReferenceId={SourceReferenceId}", sourceReferenceId);
            return;
        }

        try
        {
            for (var attempt = 0; attempt < 720; attempt++)
            {
                var lockOwner = await _distributedCache.GetStringAsync(lockKey);
                if (!string.Equals(lockOwner, args.LockToken, StringComparison.Ordinal))
                {
                    return;
                }

                var transcription = await _transcriptionAppService.GetBySourceReferenceIdAsync(sourceReferenceId);
                if (transcription != null && IsTerminalStatus(transcription.Status))
                {
                    await _distributedCache.RemoveAsync(lockKey);
                    await _distributedCache.RemoveAsync(PendingPrefix + sourceReferenceId);
                    return;
                }

                var payload = await QueryWipoAsync(sourceReferenceId, language);
                if (!string.IsNullOrWhiteSpace(payload))
                {
                    await PersistWipoPayloadAsync(sourceReferenceId, payload);

                    transcription = await _transcriptionAppService.GetBySourceReferenceIdAsync(sourceReferenceId);
                    if (transcription != null && IsTerminalStatus(transcription.Status))
                    {
                        await _distributedCache.RemoveAsync(lockKey);
                        await _distributedCache.RemoveAsync(PendingPrefix + sourceReferenceId);
                        return;
                    }
                }

                await _distributedCache.SetStringAsync(
                    lockKey,
                    args.LockToken,
                    new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(10) }
                );

                await Task.Delay(PollInterval);
            }

            await _distributedCache.RemoveAsync(lockKey);
        }
        catch (Exception ex)
        {
            await _distributedCache.RemoveAsync(lockKey);
            _logger.LogError(ex, "WIPO polling worker stopped unexpectedly. SourceReferenceId={SourceReferenceId}", sourceReferenceId);
            throw;
        }
    }

    private async Task<string> QueryWipoAsync(string sourceReferenceId, string language)
    {
        var query = $"organization_code={Uri.EscapeDataString(OrganizationCode)}&language={Uri.EscapeDataString(language)}&source_reference_id={Uri.EscapeDataString(sourceReferenceId)}";
        using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        var raw = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{WipoUsername}:{WipoPassword}"));
        httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", raw);

        try
        {
            var response = await httpClient.GetAsync($"{WipoBaseUrl}/TranscriptionResults?{query}");
            var payload = await response.Content.ReadAsStringAsync();
            return response.IsSuccessStatusCode ? payload : string.Empty;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "WIPO polling request failed. SourceReferenceId={SourceReferenceId}", sourceReferenceId);
            return string.Empty;
        }
    }

    private async Task PersistWipoPayloadAsync(string sourceReferenceId, string payload)
    {
        using var document = JsonDocument.Parse(payload);
        if (!TryGetFirstWipoStatusRecord(document.RootElement, out var first))
        {
            return;
        }

        var status = GetString(first, "status");
        var percent = GetDouble(first, "percent") ?? GetDouble(first, "percentage") ?? GetDouble(first, "progress") ?? GetDouble(first, "completion");
        var linkJson = GetNestedString(first, "link_json");

        var transcription = await _transcriptionAppService.GetBySourceReferenceIdAsync(sourceReferenceId);
        if (transcription == null)
        {
            _logger.LogWarning("Cannot persist WIPO status because the SQL transcription record is missing. SourceReferenceId={SourceReferenceId}", sourceReferenceId);
            return;
        }

        var staged = await GetPendingAsync(sourceReferenceId);
        var stagedItem = staged ?? new TranscriptionController.PendingTranscriptionCacheItem
        {
            SourceReferenceId = sourceReferenceId,
            TranscriptionId = transcription.Id,
            Language = transcription.Language,
            InputFormat = transcription.InputeFormat
        };

        stagedItem.Status = string.IsNullOrWhiteSpace(status) ? (stagedItem.Status ?? transcription.Status) : status;
        stagedItem.LastUpdatedUtc = DateTime.UtcNow;
        stagedItem.WipoStatusResponseRaw = payload;

        if (!IsTerminalStatus(stagedItem.Status) && percent.HasValue)
        {
            stagedItem.Status = status;
        }

        if (!string.IsNullOrWhiteSpace(linkJson))
        {
            stagedItem.LinkJson = linkJson;
        }

        await SetPendingAsync(stagedItem);

        var isTerminalByStatus = IsTerminalStatus(stagedItem.Status);
        var isCompletedByPercentOrStatus = IsCompletedStatus(stagedItem.Status, percent);

        if (!isTerminalByStatus && !isCompletedByPercentOrStatus)
        {
            return;
        }

        var resolvedStatus = !string.IsNullOrWhiteSpace(status)
            ? status
            : (string.IsNullOrWhiteSpace(stagedItem.Status) ? transcription.Status : stagedItem.Status);

        var resolvedLinkJson = !string.IsNullOrWhiteSpace(linkJson)
            ? linkJson
            : stagedItem.LinkJson ?? transcription.LinkJson;
        var resolvedLinkSrt = !string.IsNullOrWhiteSpace(GetNestedString(first, "link_srt"))
            ? GetNestedString(first, "link_srt")
            : stagedItem.LinkSrt ?? transcription.LinkSrt;
        var resolvedLinkHtml = !string.IsNullOrWhiteSpace(GetNestedString(first, "link_html"))
            ? GetNestedString(first, "link_html")
            : stagedItem.LinkHtml ?? transcription.LinkHtml;
        var resolvedLinkTxt = !string.IsNullOrWhiteSpace(GetNestedString(first, "link_txt"))
            ? GetNestedString(first, "link_txt")
            : stagedItem.LinkTxt ?? transcription.LinkTxt;
        var resolvedLinkDocx = !string.IsNullOrWhiteSpace(GetNestedString(first, "link_docx"))
            ? GetNestedString(first, "link_docx")
            : stagedItem.LinkDocx ?? transcription.LinkDocx;
        var resolvedLinkVerbatimDocx = !string.IsNullOrWhiteSpace(GetNestedString(first, "link_verbatimdocx"))
            ? GetNestedString(first, "link_verbatimdocx")
            : stagedItem.LinkVerbatimDocx ?? transcription.LinkVerbatimDocx;

        if (isCompletedByPercentOrStatus)
        {
            var transcript = string.Empty;
            if (!string.IsNullOrWhiteSpace(resolvedLinkJson))
            {
                transcript = await FetchJsonTextAsync(resolvedLinkJson);
            }

            await _transcriptionAppService.UpdateSystemAsync(transcription.Id, new UpdateTranscriptionDto
            {
                Title = transcription.Title,
                Description = transcription.Description,
                IsPublic = transcription.IsPublic,
                PublishedToWebCast = transcription.PublishedToWebCast,
                DateOfTranscription = transcription.DateOfTranscription,
                EventDate = transcription.EventDate,
                MediaFile = transcription.MediaFile,
                Language = transcription.Language,
                InputeFormat = transcription.InputeFormat,
                Status = resolvedStatus,
                InputSource = transcription.InputSource,
                SourceReferenceId = sourceReferenceId,
                DocumentExtension = transcription.DocumentExtension,
                LinkJson = resolvedLinkJson,
                LinkSrt = resolvedLinkSrt,
                LinkHtml = resolvedLinkHtml,
                LinkToVideo = transcription.LinkToVideo,
                LinkTxt = resolvedLinkTxt,
                LinkDocx = resolvedLinkDocx,
                LinkVerbatimDocx = resolvedLinkVerbatimDocx
            });

            if (!string.IsNullOrWhiteSpace(transcript))
            {
                await _transcriptionAppService.SaveTranscriptAsync(sourceReferenceId, transcript);
            }
        }
        else
        {
            await _transcriptionAppService.UpdateSystemAsync(transcription.Id, new UpdateTranscriptionDto
            {
                Title = transcription.Title,
                Description = transcription.Description,
                IsPublic = transcription.IsPublic,
                PublishedToWebCast = transcription.PublishedToWebCast,
                DateOfTranscription = transcription.DateOfTranscription,
                EventDate = transcription.EventDate,
                MediaFile = transcription.MediaFile,
                Language = transcription.Language,
                InputeFormat = transcription.InputeFormat,
                Status = resolvedStatus,
                InputSource = transcription.InputSource,
                SourceReferenceId = sourceReferenceId,
                DocumentExtension = transcription.DocumentExtension,
                LinkJson = resolvedLinkJson,
                LinkSrt = resolvedLinkSrt,
                LinkHtml = resolvedLinkHtml,
                LinkToVideo = transcription.LinkToVideo,
                LinkTxt = resolvedLinkTxt,
                LinkDocx = resolvedLinkDocx,
                LinkVerbatimDocx = resolvedLinkVerbatimDocx
            });
        }

        await _distributedCache.RemoveAsync(PendingPrefix + sourceReferenceId);
    }

    private static bool TryGetFirstWipoStatusRecord(JsonElement root, out JsonElement first)
    {
        first = default;

        if (root.ValueKind == JsonValueKind.Array)
        {
            using var enumerator = root.EnumerateArray();
            if (!enumerator.MoveNext())
            {
                return false;
            }

            first = enumerator.Current;
            return first.ValueKind == JsonValueKind.Object;
        }

        if (root.ValueKind == JsonValueKind.Object)
        {
            if (root.TryGetProperty("value", out var valueArray) && valueArray.ValueKind == JsonValueKind.Array)
            {
                using var wrappedEnumerator = valueArray.EnumerateArray();
                if (!wrappedEnumerator.MoveNext())
                {
                    return false;
                }

                first = wrappedEnumerator.Current;
                return first.ValueKind == JsonValueKind.Object;
            }

            first = root;
            return true;
        }

        return false;
    }

    private async Task<TranscriptionController.PendingTranscriptionCacheItem> GetPendingAsync(string sourceReferenceId)
    {
        var json = await _distributedCache.GetStringAsync(PendingPrefix + sourceReferenceId);
        return string.IsNullOrWhiteSpace(json)
            ? null
            : JsonSerializer.Deserialize<TranscriptionController.PendingTranscriptionCacheItem>(json);
    }

    private Task SetPendingAsync(TranscriptionController.PendingTranscriptionCacheItem item)
    {
        var json = JsonSerializer.Serialize(item);
        return _distributedCache.SetStringAsync(
            PendingPrefix + item.SourceReferenceId,
            json,
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(2),
                SlidingExpiration = TimeSpan.FromHours(6)
            }
        );
    }

    private async Task<string> FetchJsonTextAsync(string linkJson)
    {
        try
        {
            using var httpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            return await httpClient.GetStringAsync(linkJson);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not fetch completed WIPO transcript JSON. LinkJson={LinkJson}", linkJson);
            return string.Empty;
        }
    }

    private static string GetString(JsonElement element, string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(propertyName, out var value))
        {
            return string.Empty;
        }

        return value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : string.Empty;
    }

    private static string GetNestedString(JsonElement element, string propertyName)
    {
        var direct = GetString(element, propertyName);
        if (!string.IsNullOrWhiteSpace(direct))
        {
            return direct;
        }

        if (element.ValueKind == JsonValueKind.Object &&
            element.TryGetProperty("transcript_results", out var results) &&
            results.ValueKind == JsonValueKind.Object)
        {
            return GetString(results, propertyName);
        }

        return string.Empty;
    }

    private static double? GetDouble(JsonElement element, string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number))
        {
            return number;
        }

        if (value.ValueKind == JsonValueKind.String && double.TryParse(value.GetString(), out var parsed))
        {
            return parsed;
        }

        return null;
    }

    private static bool IsCompletedStatus(string status, double? percent)
    {
        if (percent.HasValue && percent.Value >= 100)
        {
            return true;
        }

        return status.Trim().ToLowerInvariant() is "finished" or "done" or "completed" or "success" or "successful" or "succeeded";
    }

    private static bool IsTerminalStatus(string status)
    {
        if (string.IsNullOrWhiteSpace(status)) return false;
        return status.Trim().ToLowerInvariant() is "finished" or "done" or "completed" or "success" or "successful" or "succeeded" or "failed" or "submissionfailed" or "error";
    }
}
