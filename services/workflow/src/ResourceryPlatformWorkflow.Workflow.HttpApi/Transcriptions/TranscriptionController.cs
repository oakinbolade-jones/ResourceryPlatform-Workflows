using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ResourceryPlatformWorkflow.Workflow.Transcriptions;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.BackgroundJobs;

namespace ResourceryPlatformWorkflow.Workflow.Transcriptions;

[Area(WorkflowRemoteServiceConsts.ModuleName)]
[RemoteService(Name = WorkflowRemoteServiceConsts.RemoteServiceName)]
[ApiExplorerSettings(IgnoreApi = false)]
[ApiController]
[Route("api/workflow/transcription")]
public class TranscriptionController(
    ITranscriptionAppService transcriptionAppService,
    ILogger<TranscriptionController> logger,
    IConfiguration configuration,
    IDistributedCache distributedCache,
    IBackgroundJobManager backgroundJobManager)
    : WorkflowController,
        ITranscriptionAppService
{
    private readonly ITranscriptionAppService _transcriptionAppService = transcriptionAppService ?? throw new ArgumentNullException(nameof(transcriptionAppService));
    private readonly ILogger<TranscriptionController> _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly IConfiguration _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
    private readonly IDistributedCache _distributedCache = distributedCache ?? throw new ArgumentNullException(nameof(distributedCache));
    private readonly IBackgroundJobManager _backgroundJobManager = backgroundJobManager ?? throw new ArgumentNullException(nameof(backgroundJobManager));

    // Update this in code to control where files are written.
    // Example: @"D:\RecordedVideos"
    private const string SaveRootPath = @"C:\RecordedVideos";
    private const string QueuedSubmissionSubDirectory = "queued-transcription-submissions";
    private const string DefaultWipoBaseUrl = "http://172.18.25.4:8088/S2T/API/ECOWAS";
    private const string DefaultWipoUsername = "ecowasapis2t";
    private const string DefaultWipoPassword = "ecowasapipwd";
    private const string DefaultOrganizationCode = "ECOWAS";
    private const long MaxWipoRequestBodySizeBytes = (4L * 1024 * 1024 * 1024) - 1;
    private const int MaxWipoLogPayloadLength = 800;
    private const string PendingTranscriptionCacheKeyPrefix = "workflow:transcription:pending:";
    private const string WipoPollLockKeyPrefix = "workflow:transcription:poll-lock:";
    private static readonly Regex UuidPattern = new(
        "^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[1-5][0-9a-fA-F]{3}-[89abAB][0-9a-fA-F]{3}-[0-9a-fA-F]{12}$",
        RegexOptions.Compiled
    );
    private static readonly DistributedCacheEntryOptions PendingTranscriptionCacheOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(2),
        SlidingExpiration = TimeSpan.FromHours(6)
    };

    private string WipoBaseUrl =>
        (_configuration["Transcription:Wipo:BaseUrl"] ?? DefaultWipoBaseUrl).TrimEnd('/');

    private string WipoUsername =>
        _configuration["Transcription:Wipo:Username"] ?? DefaultWipoUsername;

    private string WipoPassword =>
        _configuration["Transcription:Wipo:Password"] ?? DefaultWipoPassword;

    private string OrganizationCode =>
        _configuration["Transcription:Wipo:OrganizationCode"] ?? DefaultOrganizationCode;

    [HttpGet("{id}")]
    [AllowAnonymous]
    //[Authorize(WorkflowPermissions.Transcriptions.View)]
    public async Task<TranscriptionDto> GetAsync(Guid id)
    {
        var transcription = await _transcriptionAppService.GetAsync(id);
        return await ReconcileExistingTranscriptionFromPendingAsync(transcription);
    }

    [HttpGet]
    [AllowAnonymous]
    public Task<PagedResultDto<TranscriptionDto>> GetListAsync([FromQuery] GetTranscriptionListInput input)
    {
        return _transcriptionAppService.GetListAsync(input);
    }

    [HttpPost]
    public Task<TranscriptionDto> CreateAsync(CreateUpdateTranscriptionDto input)
    {
        input.LinkToVideo = DeriveLinkToVideo(input.LinkToVideo, input.LinkJson, input.LinkHtml);
        return _transcriptionAppService.CreateAsync(input);
    }

    [HttpPut("{id}")]
    public Task<TranscriptionDto> UpdateAsync(Guid id, UpdateTranscriptionDto input)
    {
        input.LinkToVideo = DeriveLinkToVideo(input.LinkToVideo, input.LinkJson, input.LinkHtml);
        return _transcriptionAppService.UpdateAsync(id, input);
    }

    [HttpDelete("{id}")]
    public Task DeleteAsync(Guid id)
    {
        return _transcriptionAppService.DeleteAsync(id);
    }


    [HttpGet("by-source-reference")]
    [AllowAnonymous]
    public async Task<TranscriptionDto> GetBySourceReferenceIdAsync([FromQuery] string sourceReferenceId)
    {
        var transcription = await _transcriptionAppService.GetBySourceReferenceIdAsync(sourceReferenceId);
        if (transcription == null && !string.IsNullOrWhiteSpace(sourceReferenceId))
        {
            var staged = await GetPendingTranscriptionAsync(sourceReferenceId.Trim());
            transcription = await PromoteCompletedPendingTranscriptionAsync(sourceReferenceId.Trim(), staged);
        }

        return await ReconcileExistingTranscriptionFromPendingAsync(transcription);
    }

    [HttpPost("save-transcript")]
    public async Task<TranscriptionDto> SaveTranscriptAsync([FromQuery] string sourceReferenceId, [FromBody] SaveTranscriptInput input)
    {
        var resolvedSourceReferenceId = string.IsNullOrWhiteSpace(sourceReferenceId)
            ? input?.SourceReferenceId
            : sourceReferenceId;

        Check.NotNullOrWhiteSpace(resolvedSourceReferenceId, nameof(sourceReferenceId));
        resolvedSourceReferenceId = resolvedSourceReferenceId.Trim();

        var transcript = input?.Transcript ?? string.Empty;

        try
        {
            return await _transcriptionAppService.SaveTranscriptAsync(resolvedSourceReferenceId, transcript);
        }
        catch (BusinessException ex) when (ex.Code == WorkflowErrorCodes.Transcriptions.TranscriptionNotFound)
        {
            var staged = await GetPendingTranscriptionAsync(resolvedSourceReferenceId)
                ?? new PendingTranscriptionCacheItem { SourceReferenceId = resolvedSourceReferenceId };

            staged.Transcript = transcript;
            staged.LastUpdatedUtc = DateTime.UtcNow;
            await SetPendingTranscriptionAsync(staged);

            _logger.LogInformation(
                "Transcript staged in cache because no transcription record exists yet. SourceReferenceId={SourceReferenceId}",
                resolvedSourceReferenceId
            );

            return new TranscriptionDto
            {
                Id = staged.TranscriptionId ?? Guid.Empty,
                SourceReferenceId = resolvedSourceReferenceId,
                DocumentData = staged.DocumentData,
                DocumentExtension = staged.DocumentExtension ?? string.Empty,
                Transcript = transcript,
                Status = string.IsNullOrWhiteSpace(staged.Status) ? "Draft" : staged.Status,
                Title = staged.Title ?? string.Empty,
                Description = staged.Description ?? string.Empty,
                IsPublic = staged.IsPublic,
                PublishedToWebCast = staged.PublishedToWebCast,
                DateOfTranscription = staged.DateOfTranscription ?? DateTime.UtcNow,
                EventDate = staged.EventDate,
                MediaFile = staged.MediaFile,
                Language = staged.Language ?? "en",
                InputeFormat = staged.InputFormat ?? "mp4",
                InputSource = staged.InputSource,
                LinkJson = staged.LinkJson ?? string.Empty,
                LinkSrt = staged.LinkSrt ?? string.Empty,
                LinkHtml = staged.LinkHtml ?? string.Empty,
                LinkToVideo = DeriveLinkToVideo(staged.LinkToVideo, staged.LinkJson, staged.LinkHtml),
                LinkTxt = staged.LinkTxt ?? string.Empty,
                LinkDocx = staged.LinkDocx ?? string.Empty,
                LinkVerbatimDocx = staged.LinkVerbatimDocx ?? string.Empty,
            };
        }
    }

    // Explicit interface implementation — routes through the app service.
    Task<TranscriptionDto> ITranscriptionAppService.SaveTranscriptAsync(string sourceReferenceId, string transcript)
    {
        return _transcriptionAppService.SaveTranscriptAsync(sourceReferenceId, transcript);
    }

    Task<TranscriptionDto> ITranscriptionAppService.UpdateSystemAsync(Guid id, UpdateTranscriptionDto input)
    {
        return _transcriptionAppService.UpdateSystemAsync(id, input);
    }

    [HttpPost("save-recording")]
    [RequestSizeLimit(MaxWipoRequestBodySizeBytes)] // 4 GB minus one byte
    public async Task<IActionResult> SaveRecordingAsync([FromForm] SaveRecordingInput input)
    {
        if (input.File == null || input.File.Length == 0)
        {
            return BadRequest(new { message = "No file was uploaded." });
        }

        Directory.CreateDirectory(SaveRootPath);

        var safeDirectory = ResolveSafeSubDirectory(input.DirectoryHint);
        var targetDirectory = Path.Combine(SaveRootPath, safeDirectory);
        Directory.CreateDirectory(targetDirectory);

        var extension = NormalizeExtension(input.Format, input.File.FileName);
        var safeName = $"recording-{DateTime.UtcNow:yyyyMMdd-HHmmssfff}.{extension}";
        var fullPath = Path.Combine(targetDirectory, safeName);

        await using var stream = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None);
        await input.File.CopyToAsync(stream);

        return Ok(new
        {
            message = "Recording saved.",
            path = fullPath,
            fileName = safeName,
            size = input.File.Length
        });
    }

    [HttpPost("save-info")]
    public async Task<IActionResult> SaveInfoAsync([FromBody] SaveTranscriptionInfoInput input)
    {
        if (input == null)
        {
            return BadRequest(new { message = "Invalid request body." });
        }

        if (string.IsNullOrWhiteSpace(input.Title))
        {
            return BadRequest(new { message = "Title is required." });
        }

        var sourceReferenceId = string.IsNullOrWhiteSpace(input.SourceReferenceId)
            ? Guid.NewGuid().ToString()
            : input.SourceReferenceId.Trim();
        var eventDate = input.EventDate ?? input.DateOfTranscription ?? DateTime.UtcNow;
        var inputSource = ParseInputSource(input.TranscriptionMode);
        var staged = await GetPendingTranscriptionAsync(sourceReferenceId) ?? new PendingTranscriptionCacheItem
        {
            SourceReferenceId = sourceReferenceId
        };

        var resolvedStatus = string.IsNullOrWhiteSpace(input.Status)
            ? (staged.Status ?? "Draft")
            : input.Status;

        var resolvedMediaFile = input.MediaFile ?? staged.MediaFile ?? string.Empty;
        var resolvedLanguage = string.IsNullOrWhiteSpace(input.Language)
            ? (staged.Language ?? "en")
            : input.Language;
        var resolvedInputFormat = string.IsNullOrWhiteSpace(input.InputFormat)
            ? (staged.InputFormat ?? "webm")
            : input.InputFormat;
        var resolvedTranscript = input.Transcript ?? staged.Transcript ?? string.Empty;
        var resolvedLinkJson = string.IsNullOrWhiteSpace(input.LinkJson)
            ? (staged.LinkJson ?? string.Empty)
            : input.LinkJson;
        var resolvedLinkHtml = string.IsNullOrWhiteSpace(input.LinkHtml)
            ? (staged.LinkHtml ?? string.Empty)
            : input.LinkHtml;
        var resolvedLinkToVideo = DeriveLinkToVideo(input.LinkToVideo, resolvedLinkJson, resolvedLinkHtml);

        staged.TranscriptionId = input.TranscriptionId ?? staged.TranscriptionId;
        staged.Title = input.Title.Trim();
        staged.Description = input.Description;
        staged.IsPublic = input.IsPublic;
        staged.PublishedToWebCast = input.PublishedToWebCast;
        staged.DateOfTranscription = eventDate;
        staged.EventDate = input.EventDate ?? eventDate;
        staged.MediaFile = resolvedMediaFile;
        staged.Transcript = resolvedTranscript;
        staged.LinkJson = resolvedLinkJson;
        staged.LinkHtml = resolvedLinkHtml;
        staged.LinkToVideo = resolvedLinkToVideo;
        staged.Language = resolvedLanguage;
        staged.InputFormat = resolvedInputFormat;
        staged.Status = resolvedStatus;
        staged.InputSource = inputSource;
        staged.LastUpdatedUtc = DateTime.UtcNow;

        await SetPendingTranscriptionAsync(staged);

        return Ok(new
        {
            message = "Transcription information staged.",
            transcriptionId = staged.TranscriptionId,
            sourceReferenceId = staged.SourceReferenceId,
            status = staged.Status,
        });
    }

    [HttpPost("submit-to-wipo")]
    [RequestSizeLimit(MaxWipoRequestBodySizeBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxWipoRequestBodySizeBytes)]
    [AllowAnonymous]
    public async Task<IActionResult> SubmitToWipoAsync([FromForm] SubmitToWipoInput input)
    {
        if (input.File == null || input.File.Length == 0)
        {
            return BadRequest(new { message = "No file was uploaded." });
        }

        var normalizedSourceReferenceId = NormalizeSourceReferenceIdOrNull(input.SourceReferenceId);
        if (normalizedSourceReferenceId == null)
        {
            return BadRequest(new
            {
                message = "sourceReferenceId is required and must be a valid UUID."
            });
        }

        var sourceReferenceId = normalizedSourceReferenceId;
        var language = string.IsNullOrWhiteSpace(input.Language) ? "en" : input.Language.Trim();
        var existing = await _transcriptionAppService.GetBySourceReferenceIdAsync(sourceReferenceId);
        if (existing != null)
        {
            var existingStatus = existing.Status?.Trim().ToLowerInvariant();
            var isRetryableFailure = existingStatus is "submissionfailed" or "failed" or "error";

            if (isRetryableFailure)
            {
                await _transcriptionAppService.UpdateSystemAsync(existing.Id, new UpdateTranscriptionDto
                {
                    Title = existing.Title,
                    Description = existing.Description,
                    IsPublic = existing.IsPublic,
                    PublishedToWebCast = existing.PublishedToWebCast,
                    DateOfTranscription = existing.DateOfTranscription,
                    EventDate = existing.EventDate,
                    MediaFile = input.File.FileName,
                    Language = language,
                    InputeFormat = NormalizeExtension(input.InputFormat, input.File.FileName),
                    Status = "Queued",
                    InputSource = input.InputSource,
                    SourceReferenceId = sourceReferenceId,
                    DocumentExtension = existing.DocumentExtension,
                    LinkJson = existing.LinkJson,
                    LinkSrt = existing.LinkSrt,
                    LinkHtml = existing.LinkHtml,
                    LinkToVideo = existing.LinkToVideo,
                    LinkTxt = existing.LinkTxt,
                    LinkDocx = existing.LinkDocx,
                    LinkVerbatimDocx = existing.LinkVerbatimDocx
                });

                var retryStaged = new PendingTranscriptionCacheItem
                {
                    SourceReferenceId = sourceReferenceId,
                    TranscriptionId = existing.Id,
                    Title = existing.Title,
                    Description = existing.Description,
                    IsPublic = existing.IsPublic,
                    PublishedToWebCast = existing.PublishedToWebCast,
                    DateOfTranscription = existing.DateOfTranscription,
                    EventDate = existing.EventDate,
                    MediaFile = input.File.FileName,
                    Transcript = existing.Transcript,
                    Language = language,
                    InputFormat = NormalizeExtension(input.InputFormat, input.File.FileName),
                    InputSource = input.InputSource,
                    Status = "Queued",
                    DocumentExtension = existing.DocumentExtension,
                    LinkJson = existing.LinkJson,
                    LinkSrt = existing.LinkSrt,
                    LinkHtml = existing.LinkHtml,
                    LinkTxt = existing.LinkTxt,
                    LinkDocx = existing.LinkDocx,
                    LinkVerbatimDocx = existing.LinkVerbatimDocx,
                    LastUpdatedUtc = DateTime.UtcNow
                };

                await SetPendingTranscriptionAsync(retryStaged);

                var retryFilePath = await SaveQueuedSubmissionFileAsync(input.File, sourceReferenceId, input.InputFormat);

                await _backgroundJobManager.EnqueueAsync(new SubmitToWipoBackgroundJobArgs
                {
                    TranscriptionId = existing.Id,
                    SourceReferenceId = sourceReferenceId,
                    Language = language,
                    InputFormat = NormalizeExtension(input.InputFormat, input.File.FileName),
                    FilePath = retryFilePath,
                    FileName = input.File.FileName,
                    FileContentType = input.File.ContentType
                });

                await EnqueueWipoPollerIfNeededAsync(sourceReferenceId, language);

                return Accepted(new
                {
                    message = "Failed transcription submission was re-queued.",
                    transcriptionId = existing.Id,
                    sourceReferenceId,
                    status = "Queued",
                    statusUrl = $"/api/workflow/transcription/submission-status?sourceReferenceId={Uri.EscapeDataString(sourceReferenceId)}",
                    upstreamStatusUrl = $"/api/workflow/transcription/transcription-status?sourceReferenceId={Uri.EscapeDataString(sourceReferenceId)}&language={Uri.EscapeDataString(language)}"
                });
            }

            await SetPendingTranscriptionAsync(new PendingTranscriptionCacheItem
            {
                SourceReferenceId = sourceReferenceId,
                TranscriptionId = existing.Id,
                Title = existing.Title,
                Description = existing.Description,
                IsPublic = existing.IsPublic,
                PublishedToWebCast = existing.PublishedToWebCast,
                DateOfTranscription = existing.DateOfTranscription,
                EventDate = existing.EventDate,
                MediaFile = existing.MediaFile,
                Transcript = existing.Transcript,
                Language = existing.Language,
                InputFormat = existing.InputeFormat,
                InputSource = existing.InputSource,
                Status = existing.Status,
                DocumentExtension = existing.DocumentExtension,
                LinkJson = existing.LinkJson,
                LinkSrt = existing.LinkSrt,
                LinkHtml = existing.LinkHtml,
                LinkTxt = existing.LinkTxt,
                LinkDocx = existing.LinkDocx,
                LinkVerbatimDocx = existing.LinkVerbatimDocx,
                LastUpdatedUtc = DateTime.UtcNow
            });

            return Accepted(new
            {
                message = "Transcription submission already exists; no duplicate job was queued.",
                transcriptionId = existing.Id,
                sourceReferenceId,
                status = existing.Status,
                statusUrl = $"/api/workflow/transcription/submission-status?sourceReferenceId={Uri.EscapeDataString(sourceReferenceId)}",
                upstreamStatusUrl = $"/api/workflow/transcription/transcription-status?sourceReferenceId={Uri.EscapeDataString(sourceReferenceId)}&language={Uri.EscapeDataString(existing.Language ?? language)}"
            });
        }

        PendingTranscriptionCacheItem staged;
        TranscriptionDto queuedRecord;

        try
        {
            queuedRecord = await _transcriptionAppService.CreateAsync(new CreateUpdateTranscriptionDto
            {
                Title = string.IsNullOrWhiteSpace(input.Title) ? "Untitled Transcription" : input.Title.Trim(),
                Description = input.Description ?? string.Empty,
                IsPublic = input.IsPublic,
                PublishedToWebCast = input.PublishedToWebCast,
                DateOfTranscription = input.DateOfTranscription ?? input.EventDate ?? DateTime.UtcNow,
                EventDate = input.EventDate,
                MediaFile = input.File.FileName,
                Language = language,
                InputeFormat = NormalizeExtension(input.InputFormat, input.File.FileName),
                Status = "Queued",
                InputSource = input.InputSource,
                SourceReferenceId = sourceReferenceId,
                DocumentExtension = NormalizeDocumentExtension(input.File.FileName),
                Transcript = input.Transcript ?? string.Empty
            });
        }
        catch (Exception ex)
        {
            var concurrentExisting = await _transcriptionAppService.GetBySourceReferenceIdAsync(sourceReferenceId);
            if (concurrentExisting != null)
            {
                return Accepted(new
                {
                    message = "Transcription submission already exists; no duplicate job was queued.",
                    transcriptionId = concurrentExisting.Id,
                    sourceReferenceId,
                    status = concurrentExisting.Status
                });
            }

            _logger.LogError(ex, "Failed to create durable transcription job. SourceReferenceId={SourceReferenceId}", sourceReferenceId);
            return StatusCode(503, new
            {
                message = "Unable to create the transcription job. Please retry.",
                sourceReferenceId
            });
        }

        staged = await GetPendingTranscriptionAsync(sourceReferenceId) ?? new PendingTranscriptionCacheItem
        {
            SourceReferenceId = sourceReferenceId
        };

        staged.TranscriptionId = queuedRecord.Id;
        staged.Title = string.IsNullOrWhiteSpace(input.Title) ? "Untitled Transcription" : input.Title.Trim();
        staged.Description = input.Description ?? string.Empty;
        staged.IsPublic = input.IsPublic;
        staged.PublishedToWebCast = input.PublishedToWebCast;
        staged.DateOfTranscription = input.DateOfTranscription ?? input.EventDate ?? DateTime.UtcNow;
        staged.EventDate = input.EventDate;
        staged.MediaFile = input.File.FileName;
        staged.Transcript = input.Transcript ?? string.Empty;
        staged.Language = language;
        staged.InputFormat = NormalizeExtension(input.InputFormat, input.File.FileName);
        staged.InputSource = input.InputSource;
        staged.Status = "Queued";
        staged.LastUpdatedUtc = DateTime.UtcNow;

        await SetPendingTranscriptionAsync(staged);

        var stagedFilePath = await SaveQueuedSubmissionFileAsync(input.File, sourceReferenceId, input.InputFormat);

        await _backgroundJobManager.EnqueueAsync(new SubmitToWipoBackgroundJobArgs
        {
            TranscriptionId = queuedRecord.Id,
            SourceReferenceId = sourceReferenceId,
            Language = language,
            InputFormat = NormalizeExtension(input.InputFormat, input.File.FileName),
            FilePath = stagedFilePath,
            FileName = input.File.FileName,
            FileContentType = input.File.ContentType
        });

        await EnqueueWipoPollerIfNeededAsync(sourceReferenceId, language);

        return Accepted(new
        {
            message = "Transcription upload queued.",
            transcriptionId = staged.TranscriptionId,
            sourceReferenceId,
            status = staged.Status,
            statusUrl = $"/api/workflow/transcription/submission-status?sourceReferenceId={Uri.EscapeDataString(sourceReferenceId)}",
            upstreamStatusUrl = $"/api/workflow/transcription/transcription-status?sourceReferenceId={Uri.EscapeDataString(sourceReferenceId)}&language={Uri.EscapeDataString(language)}"
        });
    }

    [HttpGet("submission-status")]
    public async Task<IActionResult> GetSubmissionStatusAsync([FromQuery] string sourceReferenceId)
    {
        var normalizedSourceReferenceId = NormalizeSourceReferenceIdOrNull(sourceReferenceId);
        if (normalizedSourceReferenceId == null)
        {
            return BadRequest(new { message = "sourceReferenceId is required and must be a valid UUID." });
        }

        sourceReferenceId = normalizedSourceReferenceId;
        var staged = await GetPendingTranscriptionAsync(sourceReferenceId);
        var transcription = await _transcriptionAppService.GetBySourceReferenceIdAsync(sourceReferenceId);

        if (transcription == null)
        {
            transcription = await PromoteCompletedPendingTranscriptionAsync(sourceReferenceId, staged);
            if (transcription != null)
            {
                staged = await GetPendingTranscriptionAsync(sourceReferenceId);
            }
        }

        if (transcription != null)
        {
            transcription = await ReconcileExistingTranscriptionFromPendingAsync(transcription, staged);
            staged ??= await GetPendingTranscriptionAsync(sourceReferenceId);

            if (HasMissingPersistedResultFields(transcription))
            {
                var backfillLanguage = staged?.Language ?? transcription.Language ?? "en";
                await TryBackfillMissingFieldsFromWipoAsync(sourceReferenceId, backfillLanguage);

                transcription = await _transcriptionAppService.GetBySourceReferenceIdAsync(sourceReferenceId);
                staged = await GetPendingTranscriptionAsync(sourceReferenceId);

                if (transcription != null)
                {
                    transcription = await ReconcileExistingTranscriptionFromPendingAsync(transcription, staged);
                    staged ??= await GetPendingTranscriptionAsync(sourceReferenceId);
                }
            }
        }

        if (staged == null && transcription == null)
        {
            return NotFound(new { message = "No transcription job was found.", sourceReferenceId });
        }

        var status = !string.IsNullOrWhiteSpace(staged?.Status)
            ? staged.Status
            : transcription?.Status ?? "Unknown";
        var language = staged?.Language ?? transcription?.Language ?? "en";
        var percentage = ResolveSubmissionPercentage(staged?.Percentage, status);
        var resolvedLinkJson = ResolveStagedOrPersistedValue(staged?.LinkJson, transcription?.LinkJson);
        var resolvedLinkSrt = ResolveStagedOrPersistedValue(staged?.LinkSrt, transcription?.LinkSrt);
        var resolvedLinkHtml = ResolveStagedOrPersistedValue(staged?.LinkHtml, transcription?.LinkHtml);
        var resolvedLinkTxt = ResolveStagedOrPersistedValue(staged?.LinkTxt, transcription?.LinkTxt);
        var resolvedLinkDocx = ResolveStagedOrPersistedValue(staged?.LinkDocx, transcription?.LinkDocx);
        var resolvedLinkVerbatimDocx = ResolveStagedOrPersistedValue(staged?.LinkVerbatimDocx, transcription?.LinkVerbatimDocx);

        if (!IsTerminalTranscriptionStatus(status))
        {
            await EnqueueWipoPollerIfNeededAsync(sourceReferenceId, language);
        }

        return Ok(new
        {
            sourceReferenceId,
            transcriptionId = staged?.TranscriptionId ?? transcription?.Id,
            status,
            language,
            percentage,
            linkJson = resolvedLinkJson,
            linkSrt = resolvedLinkSrt,
            linkHtml = resolvedLinkHtml,
            linkTxt = resolvedLinkTxt,
            linkDocx = resolvedLinkDocx,
            linkVerbatimDocx = resolvedLinkVerbatimDocx,
            lastUpdatedUtc = staged?.LastUpdatedUtc,
            transcriptAvailable = !string.IsNullOrWhiteSpace(transcription?.Transcript)
        });
    }

    private async Task<TranscriptionDto> ReconcileExistingTranscriptionFromPendingAsync(
        TranscriptionDto transcription,
        PendingTranscriptionCacheItem staged = null)
    {
        if (transcription == null || string.IsNullOrWhiteSpace(transcription.SourceReferenceId))
        {
            return transcription;
        }

        staged ??= await GetPendingTranscriptionAsync(transcription.SourceReferenceId);
        if (staged == null)
        {
            return transcription;
        }

        var resolvedStatus = string.IsNullOrWhiteSpace(staged.Status) ? transcription.Status : staged.Status;
        var resolvedDocumentExtension = string.IsNullOrWhiteSpace(staged.DocumentExtension)
            ? transcription.DocumentExtension
            : staged.DocumentExtension;
        var resolvedLinkJson = string.IsNullOrWhiteSpace(staged.LinkJson) ? transcription.LinkJson : staged.LinkJson;
        var resolvedLinkSrt = string.IsNullOrWhiteSpace(staged.LinkSrt) ? transcription.LinkSrt : staged.LinkSrt;
        var resolvedLinkHtml = string.IsNullOrWhiteSpace(staged.LinkHtml) ? transcription.LinkHtml : staged.LinkHtml;
        var resolvedLinkTxt = string.IsNullOrWhiteSpace(staged.LinkTxt) ? transcription.LinkTxt : staged.LinkTxt;
        var resolvedLinkDocx = string.IsNullOrWhiteSpace(staged.LinkDocx) ? transcription.LinkDocx : staged.LinkDocx;
        var resolvedLinkVerbatimDocx = string.IsNullOrWhiteSpace(staged.LinkVerbatimDocx)
            ? transcription.LinkVerbatimDocx
            : staged.LinkVerbatimDocx;
        var resolvedLinkToVideo = DeriveLinkToVideo(transcription.LinkToVideo, resolvedLinkJson, resolvedLinkHtml);
        var resolvedTranscript = string.IsNullOrWhiteSpace(staged.Transcript) ? transcription.Transcript : staged.Transcript;

        var hasChanges =
            !string.Equals(transcription.Status ?? string.Empty, resolvedStatus ?? string.Empty, StringComparison.Ordinal) ||
            !string.Equals(transcription.DocumentExtension ?? string.Empty, resolvedDocumentExtension ?? string.Empty, StringComparison.Ordinal) ||
            !string.Equals(transcription.LinkJson ?? string.Empty, resolvedLinkJson ?? string.Empty, StringComparison.Ordinal) ||
            !string.Equals(transcription.LinkSrt ?? string.Empty, resolvedLinkSrt ?? string.Empty, StringComparison.Ordinal) ||
            !string.Equals(transcription.LinkHtml ?? string.Empty, resolvedLinkHtml ?? string.Empty, StringComparison.Ordinal) ||
            !string.Equals(transcription.LinkToVideo ?? string.Empty, resolvedLinkToVideo ?? string.Empty, StringComparison.Ordinal) ||
            !string.Equals(transcription.LinkTxt ?? string.Empty, resolvedLinkTxt ?? string.Empty, StringComparison.Ordinal) ||
            !string.Equals(transcription.LinkDocx ?? string.Empty, resolvedLinkDocx ?? string.Empty, StringComparison.Ordinal) ||
            !string.Equals(transcription.LinkVerbatimDocx ?? string.Empty, resolvedLinkVerbatimDocx ?? string.Empty, StringComparison.Ordinal);

        var shouldPersistTranscript =
            !string.IsNullOrWhiteSpace(resolvedTranscript) &&
            !string.Equals(transcription.Transcript ?? string.Empty, resolvedTranscript, StringComparison.Ordinal);

        if (!hasChanges && !shouldPersistTranscript)
        {
            if (IsTerminalTranscriptionStatus(resolvedStatus))
            {
                await RemovePendingTranscriptionAsync(transcription.SourceReferenceId);
            }

            return transcription;
        }

        var update = new UpdateTranscriptionDto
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
            SourceReferenceId = transcription.SourceReferenceId,
            DocumentExtension = !string.IsNullOrWhiteSpace(staged?.DocumentExtension)
                ? staged.DocumentExtension
                : transcription.DocumentExtension,
            LinkJson = resolvedLinkJson,
            LinkSrt = resolvedLinkSrt,
            LinkHtml = resolvedLinkHtml,
            LinkToVideo = DeriveLinkToVideo(transcription.LinkToVideo, resolvedLinkJson, resolvedLinkHtml),
            LinkTxt = resolvedLinkTxt,
            LinkDocx = resolvedLinkDocx,
            LinkVerbatimDocx = resolvedLinkVerbatimDocx
        };

        await _transcriptionAppService.UpdateSystemAsync(transcription.Id, update);

        if (!string.IsNullOrWhiteSpace(resolvedTranscript) &&
            !string.Equals(transcription.Transcript ?? string.Empty, resolvedTranscript, StringComparison.Ordinal))
        {
            await _transcriptionAppService.SaveTranscriptAsync(transcription.SourceReferenceId, resolvedTranscript);
        }

        await RemovePendingTranscriptionAsync(transcription.SourceReferenceId);
        return await _transcriptionAppService.GetAsync(transcription.Id);
    }

    private static string ResolveStagedOrPersistedValue(string stagedValue, string persistedValue)
    {
        return !string.IsNullOrWhiteSpace(stagedValue)
            ? stagedValue
            : persistedValue;
    }

    private static double ResolveSubmissionPercentage(double? explicitPercentage, string status)
    {
        if (explicitPercentage.HasValue)
        {
            if (double.IsNaN(explicitPercentage.Value))
            {
                return 0;
            }

            return Math.Clamp(explicitPercentage.Value, 0, 100);
        }

        return status?.Trim().ToLowerInvariant() switch
        {
            "queued" or "pending" or "draft" => 5,
            "submitting" => 10,
            "submitted" => 20,
            "processing" or "inprogress" => 40,
            "finished" or "done" or "completed" or "success" or "successful" or "succeeded" => 100,
            _ => 0
        };
    }

    private static string ResolveEmptyPersistedValue(string persistedValue, string reconciledValue)
    {
        return string.IsNullOrWhiteSpace(persistedValue)
            ? reconciledValue
            : persistedValue;
    }

    private static bool HasMissingPersistedResultFields(TranscriptionDto transcription)
    {
        if (transcription == null)
        {
            return false;
        }

        return string.IsNullOrWhiteSpace(transcription.Transcript)
               || string.IsNullOrWhiteSpace(transcription.LinkJson)
               || string.IsNullOrWhiteSpace(transcription.LinkSrt)
               || string.IsNullOrWhiteSpace(transcription.LinkHtml)
               || string.IsNullOrWhiteSpace(transcription.LinkTxt)
               || string.IsNullOrWhiteSpace(transcription.LinkDocx)
               || string.IsNullOrWhiteSpace(transcription.LinkVerbatimDocx);
    }

    private async Task TryBackfillMissingFieldsFromWipoAsync(string sourceReferenceId, string language)
    {
        try
        {
            var payload = await QueryWipoStatusPayloadAsync(sourceReferenceId, language);
            if (string.IsNullOrWhiteSpace(payload))
            {
                return;
            }

            await ProcessWipoStatusPayloadAsync(sourceReferenceId, payload);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(
                ex,
                "WIPO backfill payload was not valid JSON. SourceReferenceId={SourceReferenceId}",
                sourceReferenceId
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Failed to backfill missing transcription result fields from WIPO. SourceReferenceId={SourceReferenceId}",
                sourceReferenceId
            );
        }
    }

    private async Task<string> QueryWipoStatusPayloadAsync(string sourceReferenceId, string language)
    {
        var normalizedLanguage = string.IsNullOrWhiteSpace(language) ? "en" : language.Trim();
        var query =
            $"organization_code={Uri.EscapeDataString(OrganizationCode)}" +
            $"&language={Uri.EscapeDataString(normalizedLanguage)}" +
            $"&source_reference_id={Uri.EscapeDataString(sourceReferenceId)}";

        var endpoint = $"{WipoBaseUrl}/TranscriptionResults?{query}";
        using var httpClient = CreateWipoClient();

        var response = await httpClient.GetAsync(endpoint);
        var payload = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode &&
            normalizedLanguage.Equals("xx", StringComparison.OrdinalIgnoreCase))
        {
            var fallbackQuery =
                $"organization_code={Uri.EscapeDataString(OrganizationCode)}" +
                $"&language={Uri.EscapeDataString("en")}" +
                $"&source_reference_id={Uri.EscapeDataString(sourceReferenceId)}";

            var fallbackEndpoint = $"{WipoBaseUrl}/TranscriptionResults?{fallbackQuery}";
            response = await httpClient.GetAsync(fallbackEndpoint);
            payload = await response.Content.ReadAsStringAsync();
        }

        if (!response.IsSuccessStatusCode)
        {
            return string.Empty;
        }

        return payload;
    }

    private async Task<TranscriptionDto> PromoteCompletedPendingTranscriptionAsync(
        string sourceReferenceId,
        PendingTranscriptionCacheItem staged)
    {
        if (string.IsNullOrWhiteSpace(sourceReferenceId) || staged == null)
        {
            return null;
        }

        if (!IsTerminalTranscriptionStatus(staged.Status))
        {
            return null;
        }

        try
        {
            var current = await _transcriptionAppService.GetBySourceReferenceIdAsync(sourceReferenceId);
            if (current != null)
            {
                var updateDto = new UpdateTranscriptionDto
                {
                    Title = string.IsNullOrWhiteSpace(staged.Title) ? current.Title : staged.Title,
                    Description = string.IsNullOrWhiteSpace(staged.Description) ? current.Description : staged.Description,
                    IsPublic = staged.IsPublic,
                    PublishedToWebCast = staged.PublishedToWebCast,
                    DateOfTranscription = staged.DateOfTranscription ?? current.DateOfTranscription,
                    EventDate = staged.EventDate ?? current.EventDate,
                    MediaFile = string.IsNullOrWhiteSpace(staged.MediaFile) ? current.MediaFile : staged.MediaFile,
                    Language = string.IsNullOrWhiteSpace(staged.Language) ? current.Language : staged.Language,
                    InputeFormat = string.IsNullOrWhiteSpace(staged.InputFormat) ? current.InputeFormat : staged.InputFormat,
                    Status = string.IsNullOrWhiteSpace(staged.Status) ? current.Status : staged.Status,
                    InputSource = staged.InputSource == default ? current.InputSource : staged.InputSource,
                    SourceReferenceId = current.SourceReferenceId,
                    DocumentExtension = string.IsNullOrWhiteSpace(staged.DocumentExtension) ? current.DocumentExtension : staged.DocumentExtension,
                    LinkJson = string.IsNullOrWhiteSpace(staged.LinkJson) ? current.LinkJson : staged.LinkJson,
                    LinkSrt = string.IsNullOrWhiteSpace(staged.LinkSrt) ? current.LinkSrt : staged.LinkSrt,
                    LinkHtml = string.IsNullOrWhiteSpace(staged.LinkHtml) ? current.LinkHtml : staged.LinkHtml,
                    LinkToVideo = DeriveLinkToVideo(current.LinkToVideo, staged.LinkJson, staged.LinkHtml),
                    LinkTxt = string.IsNullOrWhiteSpace(staged.LinkTxt) ? current.LinkTxt : staged.LinkTxt,
                    LinkDocx = string.IsNullOrWhiteSpace(staged.LinkDocx) ? current.LinkDocx : staged.LinkDocx,
                    LinkVerbatimDocx = string.IsNullOrWhiteSpace(staged.LinkVerbatimDocx) ? current.LinkVerbatimDocx : staged.LinkVerbatimDocx
                };

                await _transcriptionAppService.UpdateSystemAsync(current.Id, updateDto);

                if (!string.IsNullOrWhiteSpace(staged.Transcript))
                {
                    await _transcriptionAppService.SaveTranscriptAsync(sourceReferenceId, staged.Transcript);
                }

                if (IsTerminalTranscriptionStatus(updateDto.Status))
                {
                    await RemovePendingTranscriptionAsync(sourceReferenceId);
                }

                return await _transcriptionAppService.GetAsync(current.Id);
            }

            // Explicitly avoid creating new rows from status-check reconciliation.
            _logger.LogWarning(
                "Completed staged transcription found without matching DB record. Update-only reconciliation skipped. SourceReferenceId={SourceReferenceId}, StagedStatus={StagedStatus}, HasLinkJson={HasLinkJson}, HasTranscript={HasTranscript}",
                sourceReferenceId,
                staged.Status,
                !string.IsNullOrWhiteSpace(staged.LinkJson),
                !string.IsNullOrWhiteSpace(staged.Transcript)
            );

            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to promote completed pending transcription to DB. SourceReferenceId={SourceReferenceId}",
                sourceReferenceId
            );

            return null;
        }
    }

    [HttpGet("transcription-status")]
    public async Task<IActionResult> GetTranscriptionStatusAsync([FromQuery] string sourceReferenceId, [FromQuery] string language = "en")
    {
        var normalizedSourceReferenceId = NormalizeSourceReferenceIdOrNull(sourceReferenceId);
        if (normalizedSourceReferenceId == null)
        {
            return BadRequest(new { message = "sourceReferenceId is required and must be a valid UUID." });
        }

        sourceReferenceId = normalizedSourceReferenceId;

        var normalizedLanguage = string.IsNullOrWhiteSpace(language) ? "en" : language.Trim();
        await EnqueueWipoPollerIfNeededAsync(sourceReferenceId, normalizedLanguage);

        var query =
            $"organization_code={Uri.EscapeDataString(OrganizationCode)}" +
            $"&language={Uri.EscapeDataString(normalizedLanguage)}" +
            $"&source_reference_id={Uri.EscapeDataString(sourceReferenceId)}";

        var endpoint = $"{WipoBaseUrl}/TranscriptionResults?{query}";

        using var httpClient = CreateWipoClient();
        _logger.LogInformation(
            "WIPO status request prepared. Endpoint={Endpoint}, SourceReferenceId={SourceReferenceId}, Language={Language}",
            endpoint,
            sourceReferenceId,
            language
        );
        HttpResponseMessage response;
        string payload;

        try
        {
            response = await httpClient.GetAsync(endpoint);
            payload = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode &&
                normalizedLanguage.Equals("xx", StringComparison.OrdinalIgnoreCase))
            {
                var fallbackQuery =
                    $"organization_code={Uri.EscapeDataString(OrganizationCode)}" +
                    $"&language={Uri.EscapeDataString("en")}" +
                    $"&source_reference_id={Uri.EscapeDataString(sourceReferenceId)}";
                var fallbackEndpoint = $"{WipoBaseUrl}/TranscriptionResults?{fallbackQuery}";

                _logger.LogWarning(
                    "WIPO status query failed for floor language xx. Retrying with fallback language en. SourceReferenceId={SourceReferenceId}, OriginalStatusCode={StatusCode}",
                    sourceReferenceId,
                    (int)response.StatusCode
                );

                response = await httpClient.GetAsync(fallbackEndpoint);
                payload = await response.Content.ReadAsStringAsync();

                _logger.LogInformation(
                    "WIPO status fallback response. StatusCode={StatusCode}, SourceReferenceId={SourceReferenceId}, BodySnippet={BodySnippet}",
                    (int)response.StatusCode,
                    sourceReferenceId,
                    TruncateForLog(payload)
                );
            }
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(
                ex,
                "WIPO status connection failed. Endpoint={Endpoint}, SourceReferenceId={SourceReferenceId}",
                endpoint,
                sourceReferenceId
            );
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                message = "Unable to reach WIPO transcription service.",
                endpoint,
                sourceReferenceId,
                details = ex.Message
            });
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogError(
                ex,
                "WIPO status request timed out. Endpoint={Endpoint}, SourceReferenceId={SourceReferenceId}",
                endpoint,
                sourceReferenceId
            );
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                message = "WIPO transcription service timed out.",
                endpoint,
                sourceReferenceId,
                details = ex.Message
            });
        }
        _logger.LogInformation(
            "WIPO status response. StatusCode={StatusCode}, BodySnippet={BodySnippet}",
            (int)response.StatusCode,
            TruncateForLog(payload)
        );

        if (!response.IsSuccessStatusCode)
        {
            return StatusCode((int)response.StatusCode, new
            {
                message = "WIPO status query failed",
                sourceReferenceId,
                details = payload
            });
        }

        try
        {
            await ProcessWipoStatusPayloadAsync(sourceReferenceId, payload);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(
                ex,
                "WIPO status payload was not valid JSON. Returning raw payload. SourceReferenceId={SourceReferenceId}",
                sourceReferenceId
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to process WIPO status payload. SourceReferenceId={SourceReferenceId}",
                sourceReferenceId
            );
            // Do not fail status retrieval if local persistence/parsing has an issue.
            // Return upstream payload so clients can continue polling and display progress.
        }

        return Content(payload, "application/json");
    }

    [HttpPost("wipo-callback")]
    [AllowAnonymous]
    public async Task<IActionResult> WipoCallbackAsync([FromBody] JsonElement payload)
    {
        if (payload.ValueKind is not JsonValueKind.Array and not JsonValueKind.Object)
        {
            return BadRequest(new { message = "Invalid callback payload." });
        }

        var first = payload.ValueKind == JsonValueKind.Array
            ? payload.EnumerateArray().FirstOrDefault()
            : payload;

        var sourceReferenceId = GetJsonStringProperty(first, "source_reference_id");
        if (string.IsNullOrWhiteSpace(sourceReferenceId))
        {
            sourceReferenceId = GetJsonStringProperty(first, "sourceReferenceId");
        }

        if (string.IsNullOrWhiteSpace(sourceReferenceId))
        {
            return BadRequest(new { message = "sourceReferenceId is required in callback payload." });
        }

        var payloadText = payload.GetRawText();
        await ProcessWipoStatusPayloadAsync(sourceReferenceId, payloadText);

        return Ok(new
        {
            message = "Callback processed.",
            sourceReferenceId
        });
    }

    private async Task ProcessWipoStatusPayloadAsync(string sourceReferenceId, string payload)
    {
        sourceReferenceId = sourceReferenceId?.Trim();

        var parsedStatus = string.Empty;
        double? parsedPercent = null;
        var linkJson = string.Empty;
        var linkSrt = string.Empty;
        var linkHtml = string.Empty;
        var linkTxt = string.Empty;
        var linkDocx = string.Empty;
        var linkVerbatimDocx = string.Empty;

        using (var json = JsonDocument.Parse(payload))
        {
            if (!TryGetFirstWipoStatusRecord(json.RootElement, out var first))
            {
                _logger.LogInformation(
                    "WIPO returned no status record for source reference. SourceReferenceId={SourceReferenceId}",
                    sourceReferenceId
                );
                return;
            }

            parsedStatus = GetJsonStringProperty(first, "status");
            parsedPercent = GetJsonNumberProperty(first, "percent")
                ?? GetJsonNumberProperty(first, "percentage")
                ?? GetJsonNumberProperty(first, "progress")
                ?? GetJsonNumberProperty(first, "completion");
            linkJson = GetTranscriptResultLink(first, "link_json");
            linkSrt = GetTranscriptResultLink(first, "link_srt");
            linkHtml = GetTranscriptResultLink(first, "link_html");
            linkTxt = GetTranscriptResultLink(first, "link_txt");
            linkDocx = GetTranscriptResultLink(first, "link_docx");
            linkVerbatimDocx = GetTranscriptResultLink(first, "link_verbatimdocx");
        }

        var transcription = await _transcriptionAppService.GetBySourceReferenceIdAsync(sourceReferenceId);
        var staged = await GetPendingTranscriptionAsync(sourceReferenceId);
        var isCompleted = IsCompletedStatus(parsedStatus, parsedPercent);

        _logger.LogInformation(
            "WIPO status parsed. SourceReferenceId={SourceReferenceId}, ParsedStatus={ParsedStatus}, ParsedPercent={ParsedPercent}, IsCompleted={IsCompleted}, HasDbRecord={HasDbRecord}, HasStagedRecord={HasStagedRecord}",
            sourceReferenceId,
            parsedStatus,
            parsedPercent,
            isCompleted,
            transcription != null,
            staged != null
        );

        // When the transcription is complete and a JSON result link is available, fetch its content
        // to populate the Transcript field in the database.
        var fetchedTranscriptJson = string.Empty;
        if (isCompleted && !string.IsNullOrWhiteSpace(linkJson))
        {
            fetchedTranscriptJson = await FetchLinkJsonContentAsync(linkJson);
        }

        if (transcription != null)
        {
            var resolvedStatus = !string.IsNullOrWhiteSpace(parsedStatus)
                ? parsedStatus
                : transcription.Status;
            var isResolvedCompleted = IsCompletedStatus(resolvedStatus, parsedPercent);

            var resolvedLinkJson = !string.IsNullOrWhiteSpace(linkJson)
                ? linkJson
                : staged?.LinkJson ?? transcription.LinkJson;
            var resolvedLinkSrt = !string.IsNullOrWhiteSpace(linkSrt)
                ? linkSrt
                : staged?.LinkSrt ?? transcription.LinkSrt;
            var resolvedLinkHtml = !string.IsNullOrWhiteSpace(linkHtml)
                ? linkHtml
                : staged?.LinkHtml ?? transcription.LinkHtml;
            var resolvedLinkTxt = !string.IsNullOrWhiteSpace(linkTxt)
                ? linkTxt
                : staged?.LinkTxt ?? transcription.LinkTxt;
            var resolvedLinkDocx = !string.IsNullOrWhiteSpace(linkDocx)
                ? linkDocx
                : staged?.LinkDocx ?? transcription.LinkDocx;
            var resolvedLinkVerbatimDocx = !string.IsNullOrWhiteSpace(linkVerbatimDocx)
                ? linkVerbatimDocx
                : staged?.LinkVerbatimDocx ?? transcription.LinkVerbatimDocx;

            resolvedLinkJson = ResolveEmptyPersistedValue(transcription.LinkJson, resolvedLinkJson);
            resolvedLinkSrt = ResolveEmptyPersistedValue(transcription.LinkSrt, resolvedLinkSrt);
            resolvedLinkHtml = ResolveEmptyPersistedValue(transcription.LinkHtml, resolvedLinkHtml);
            resolvedLinkTxt = ResolveEmptyPersistedValue(transcription.LinkTxt, resolvedLinkTxt);
            resolvedLinkDocx = ResolveEmptyPersistedValue(transcription.LinkDocx, resolvedLinkDocx);
            resolvedLinkVerbatimDocx = ResolveEmptyPersistedValue(transcription.LinkVerbatimDocx, resolvedLinkVerbatimDocx);

            if (!isResolvedCompleted)
            {
                if (staged != null)
                {
                    staged.Status = string.IsNullOrWhiteSpace(parsedStatus) ? staged.Status : parsedStatus;
                    staged.Percentage = parsedPercent ?? staged.Percentage;
                    staged.LinkJson = string.IsNullOrWhiteSpace(linkJson) ? staged.LinkJson : linkJson;
                    staged.LinkSrt = string.IsNullOrWhiteSpace(linkSrt) ? staged.LinkSrt : linkSrt;
                    staged.LinkHtml = string.IsNullOrWhiteSpace(linkHtml) ? staged.LinkHtml : linkHtml;
                    staged.LinkToVideo = DeriveLinkToVideo(staged.LinkToVideo, staged.LinkJson, staged.LinkHtml);
                    staged.LinkTxt = string.IsNullOrWhiteSpace(linkTxt) ? staged.LinkTxt : linkTxt;
                    staged.LinkDocx = string.IsNullOrWhiteSpace(linkDocx) ? staged.LinkDocx : linkDocx;
                    staged.LinkVerbatimDocx = string.IsNullOrWhiteSpace(linkVerbatimDocx) ? staged.LinkVerbatimDocx : linkVerbatimDocx;
                    staged.WipoStatusResponseRaw = payload;
                    staged.LastUpdatedUtc = DateTime.UtcNow;
                    await SetPendingTranscriptionAsync(staged);
                }

                // Backfill only missing DB result fields when WIPO already has links, without persisting transient status.
                if (HasMissingPersistedResultFields(transcription))
                {
                    var resolvedTranscriptForBackfill = transcription.Transcript;
                    if (string.IsNullOrWhiteSpace(resolvedTranscriptForBackfill) && !string.IsNullOrWhiteSpace(resolvedLinkJson))
                    {
                        resolvedTranscriptForBackfill = await FetchLinkJsonContentAsync(resolvedLinkJson);
                    }

                    var hasBackfillValues =
                        !string.IsNullOrWhiteSpace(resolvedLinkJson) ||
                        !string.IsNullOrWhiteSpace(resolvedLinkSrt) ||
                        !string.IsNullOrWhiteSpace(resolvedLinkHtml) ||
                        !string.IsNullOrWhiteSpace(resolvedLinkTxt) ||
                        !string.IsNullOrWhiteSpace(resolvedLinkDocx) ||
                        !string.IsNullOrWhiteSpace(resolvedLinkVerbatimDocx) ||
                        !string.IsNullOrWhiteSpace(resolvedTranscriptForBackfill);

                    if (hasBackfillValues)
                    {
                        var backfillUpdate = new UpdateTranscriptionDto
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
                            Status = transcription.Status,
                            InputSource = transcription.InputSource,
                            SourceReferenceId = transcription.SourceReferenceId,
                            DocumentExtension = !string.IsNullOrWhiteSpace(staged?.DocumentExtension)
                                ? staged.DocumentExtension
                                : transcription.DocumentExtension,
                            LinkJson = resolvedLinkJson,
                            LinkSrt = resolvedLinkSrt,
                            LinkHtml = resolvedLinkHtml,
                            LinkToVideo = DeriveLinkToVideo(transcription.LinkToVideo, resolvedLinkJson, resolvedLinkHtml),
                            LinkTxt = resolvedLinkTxt,
                            LinkDocx = resolvedLinkDocx,
                            LinkVerbatimDocx = resolvedLinkVerbatimDocx
                        };

                        await _transcriptionAppService.UpdateSystemAsync(transcription.Id, backfillUpdate);

                        if (!string.IsNullOrWhiteSpace(resolvedTranscriptForBackfill) &&
                            !string.Equals(transcription.Transcript ?? string.Empty, resolvedTranscriptForBackfill, StringComparison.Ordinal))
                        {
                            await _transcriptionAppService.SaveTranscriptAsync(transcription.SourceReferenceId, resolvedTranscriptForBackfill);
                        }
                    }
                }

                return;
            }

            _logger.LogInformation(
                "Persisting completed transcription update. SourceReferenceId={SourceReferenceId}, TranscriptionId={TranscriptionId}, ResolvedStatus={ResolvedStatus}, ParsedPercent={ParsedPercent}",
                sourceReferenceId,
                transcription.Id,
                resolvedStatus,
                parsedPercent
            );

            // Use fetched JSON transcript if available; otherwise keep existing value.
            // Persist WIPO status/result fields without replacing non-empty database values.
            var resolvedTranscript = string.IsNullOrWhiteSpace(transcription.Transcript)
                ? fetchedTranscriptJson
                : transcription.Transcript;

            var update = new UpdateTranscriptionDto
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
                SourceReferenceId = transcription.SourceReferenceId,
                DocumentExtension = !string.IsNullOrWhiteSpace(staged?.DocumentExtension)
                    ? staged.DocumentExtension
                    : transcription.DocumentExtension,
                LinkJson = resolvedLinkJson,
                LinkSrt = resolvedLinkSrt,
                LinkHtml = resolvedLinkHtml,
                LinkToVideo = DeriveLinkToVideo(transcription.LinkToVideo, resolvedLinkJson, resolvedLinkHtml),
                LinkTxt = resolvedLinkTxt,
                LinkDocx = resolvedLinkDocx,
                LinkVerbatimDocx = resolvedLinkVerbatimDocx
            };

            await _transcriptionAppService.UpdateSystemAsync(transcription.Id, update);

            if (!string.IsNullOrWhiteSpace(resolvedTranscript) &&
                !string.Equals(transcription.Transcript ?? string.Empty, resolvedTranscript, StringComparison.Ordinal))
            {
                await _transcriptionAppService.SaveTranscriptAsync(transcription.SourceReferenceId, resolvedTranscript);
            }

            await RemovePendingTranscriptionAsync(sourceReferenceId);
        }
        else
        {
            if (staged == null && isCompleted)
            {
                staged = new PendingTranscriptionCacheItem
                {
                    SourceReferenceId = sourceReferenceId,
                    Status = parsedStatus,
                    Language = "en",
                    InputFormat = "webm",
                    LastUpdatedUtc = DateTime.UtcNow
                };

                _logger.LogInformation(
                    "No existing transcription or staged cache was found. Creating staged item from completed WIPO payload. SourceReferenceId={SourceReferenceId}",
                    sourceReferenceId
                );
            }

            if (staged == null)
            {
                return;
            }

            staged.Status = string.IsNullOrWhiteSpace(parsedStatus) ? staged.Status : parsedStatus;
            staged.Percentage = parsedPercent ?? staged.Percentage;
            staged.LinkJson = string.IsNullOrWhiteSpace(linkJson) ? staged.LinkJson : linkJson;
            staged.LinkSrt = string.IsNullOrWhiteSpace(linkSrt) ? staged.LinkSrt : linkSrt;
            staged.LinkHtml = string.IsNullOrWhiteSpace(linkHtml) ? staged.LinkHtml : linkHtml;
            staged.LinkToVideo = DeriveLinkToVideo(staged.LinkToVideo, staged.LinkJson, staged.LinkHtml);
            staged.LinkTxt = string.IsNullOrWhiteSpace(linkTxt) ? staged.LinkTxt : linkTxt;
            staged.LinkDocx = string.IsNullOrWhiteSpace(linkDocx) ? staged.LinkDocx : linkDocx;
            staged.LinkVerbatimDocx = string.IsNullOrWhiteSpace(linkVerbatimDocx) ? staged.LinkVerbatimDocx : linkVerbatimDocx;
            // Persist fetched transcript JSON into the staged cache if available.
            if (!string.IsNullOrWhiteSpace(fetchedTranscriptJson))
            {
                staged.Transcript = fetchedTranscriptJson;
            }
            staged.WipoStatusResponseRaw = payload;
            staged.LastUpdatedUtc = DateTime.UtcNow;

            if (IsCompletedStatus(staged.Status, parsedPercent))
            {
                _logger.LogInformation(
                    "Promoting staged transcription to database. SourceReferenceId={SourceReferenceId}, ExistingTranscriptionId={TranscriptionId}, StagedStatus={StagedStatus}, ParsedPercent={ParsedPercent}",
                    sourceReferenceId,
                    staged.TranscriptionId,
                    staged.Status,
                    parsedPercent
                );

                var createOrUpdateDto = new CreateUpdateTranscriptionDto
                {
                    Title = string.IsNullOrWhiteSpace(staged.Title) ? "Untitled Transcription" : staged.Title,
                    Description = staged.Description,
                    IsPublic = staged.IsPublic,
                    PublishedToWebCast = staged.PublishedToWebCast,
                    DateOfTranscription = staged.DateOfTranscription ?? DateTime.UtcNow,
                    EventDate = staged.EventDate,
                    MediaFile = staged.MediaFile ?? string.Empty,
                    Language = string.IsNullOrWhiteSpace(staged.Language) ? "en" : staged.Language,
                    InputeFormat = string.IsNullOrWhiteSpace(staged.InputFormat) ? "webm" : staged.InputFormat,
                    Status = staged.Status,
                    InputSource = staged.InputSource,
                    SourceReferenceId = staged.SourceReferenceId,
                    DocumentExtension = staged.DocumentExtension,
                    LinkJson = staged.LinkJson,
                    LinkSrt = staged.LinkSrt,
                    LinkHtml = staged.LinkHtml,
                    LinkToVideo = DeriveLinkToVideo(staged.LinkToVideo, staged.LinkJson, staged.LinkHtml),
                    LinkTxt = staged.LinkTxt,
                    LinkDocx = staged.LinkDocx,
                    LinkVerbatimDocx = staged.LinkVerbatimDocx
                };

                try
                {
                    if (staged.TranscriptionId.HasValue)
                    {
                        var updateDto = new UpdateTranscriptionDto
                        {
                            Title = createOrUpdateDto.Title,
                            Description = createOrUpdateDto.Description,
                            IsPublic = createOrUpdateDto.IsPublic,
                            PublishedToWebCast = createOrUpdateDto.PublishedToWebCast,
                            DateOfTranscription = createOrUpdateDto.DateOfTranscription,
                            EventDate = createOrUpdateDto.EventDate,
                            MediaFile = createOrUpdateDto.MediaFile,
                            Language = createOrUpdateDto.Language,
                            InputeFormat = createOrUpdateDto.InputeFormat,
                            Status = createOrUpdateDto.Status,
                            InputSource = createOrUpdateDto.InputSource,
                            SourceReferenceId = createOrUpdateDto.SourceReferenceId,
                            DocumentExtension = createOrUpdateDto.DocumentExtension,
                            LinkJson = createOrUpdateDto.LinkJson,
                            LinkSrt = createOrUpdateDto.LinkSrt,
                            LinkHtml = createOrUpdateDto.LinkHtml,
                            LinkToVideo = createOrUpdateDto.LinkToVideo,
                            LinkTxt = createOrUpdateDto.LinkTxt,
                            LinkDocx = createOrUpdateDto.LinkDocx,
                            LinkVerbatimDocx = createOrUpdateDto.LinkVerbatimDocx
                        };

                        await _transcriptionAppService.UpdateSystemAsync(staged.TranscriptionId.Value, updateDto);

                        if (!string.IsNullOrWhiteSpace(staged.Transcript))
                        {
                            await _transcriptionAppService.SaveTranscriptAsync(staged.SourceReferenceId, staged.Transcript);
                        }
                    }
                    else
                    {
                        var created = await _transcriptionAppService.CreateAsync(createOrUpdateDto);
                        staged.TranscriptionId = created.Id;

                        if (!string.IsNullOrWhiteSpace(staged.Transcript))
                        {
                            await _transcriptionAppService.SaveTranscriptAsync(staged.SourceReferenceId, staged.Transcript);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        ex,
                        "Failed to persist completed transcription payload. SourceReferenceId={SourceReferenceId}",
                        sourceReferenceId
                    );
                    throw;
                }

                await RemovePendingTranscriptionAsync(sourceReferenceId);
            }
            else
            {
                await SetPendingTranscriptionAsync(staged);
            }
        }
    }

    private async Task EnqueueWipoPollerIfNeededAsync(string sourceReferenceId, string language)
    {
        var lockKey = WipoPollLockKeyPrefix + sourceReferenceId;
        var existingToken = await _distributedCache.GetStringAsync(lockKey);
        if (!string.IsNullOrWhiteSpace(existingToken))
        {
            return;
        }

        var lockToken = Guid.NewGuid().ToString("N");
        await _distributedCache.SetStringAsync(
            lockKey,
            lockToken,
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(4)
            }
        );

        await _backgroundJobManager.EnqueueAsync(new PollWipoTranscriptionBackgroundJobArgs
        {
            SourceReferenceId = sourceReferenceId,
            Language = language,
            LockToken = lockToken
        });
    }

    private static bool IsTerminalTranscriptionStatus(string status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return false;
        }

        return status.Trim().ToLowerInvariant() is
            "finished" or "done" or "completed" or "success" or "successful" or "succeeded" or
            "failed" or "submissionfailed" or "error";
    }

    private async Task<string> FetchLinkJsonContentAsync(string linkJsonUrl)
    {
        if (!Uri.TryCreate(linkJsonUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            _logger.LogWarning(
                "LinkJson URL is invalid or not an absolute HTTP/HTTPS URL. Url={Url}",
                linkJsonUrl
            );
            return string.Empty;
        }

        _logger.LogInformation("Fetching transcript JSON from link_json. Url={Url}", linkJsonUrl);

        try
        {
            using var httpClient = CreateWipoClient();
            var response = await httpClient.GetAsync(uri);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Failed to fetch transcript JSON from link_json. Url={Url}, StatusCode={StatusCode}",
                    linkJsonUrl,
                    (int)response.StatusCode
                );
                return string.Empty;
            }

            var content = await response.Content.ReadAsStringAsync();
            _logger.LogInformation(
                "Transcript JSON fetched successfully from link_json. Url={Url}, Length={Length}",
                linkJsonUrl,
                content.Length
            );
            return content;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _logger.LogError(
                ex,
                "Error fetching transcript JSON from link_json. Url={Url}",
                linkJsonUrl
            );
            return string.Empty;
        }
    }

    [HttpPost("sync-transcript-from-link-json")]
    public async Task<IActionResult> SyncTranscriptFromLinkJsonAsync([FromQuery] string sourceReferenceId)
    {
        if (string.IsNullOrWhiteSpace(sourceReferenceId))
        {
            return BadRequest(new { message = L["Transcription:SourceReferenceIdRequired"] });
        }

        sourceReferenceId = sourceReferenceId.Trim();

        var transcription = await _transcriptionAppService.GetBySourceReferenceIdAsync(sourceReferenceId);
        if (transcription == null)
        {
            return NotFound(new { message = L["Transcription:NotFound"], sourceReferenceId });
        }

        if (string.IsNullOrWhiteSpace(transcription.LinkJson))
        {
            return BadRequest(new { message = L["Transcription:LinkJsonUnavailable"], sourceReferenceId });
        }

        var fetchedTranscriptJson = await FetchLinkJsonContentAsync(transcription.LinkJson);
        if (string.IsNullOrWhiteSpace(fetchedTranscriptJson))
        {
            return StatusCode(StatusCodes.Status502BadGateway, new
            {
                message = L["Transcription:LinkJsonFetchFailed"],
                sourceReferenceId,
                linkJson = transcription.LinkJson
            });
        }

        await _transcriptionAppService.SaveTranscriptAsync(sourceReferenceId, fetchedTranscriptJson);

        return Ok(new
        {
            message = L["Transcription:SyncFromLinkJsonSuccess"],
            sourceReferenceId,
            transcriptionId = transcription.Id,
            transcriptLength = fetchedTranscriptJson.Length,
            linkJson = transcription.LinkJson
        });
    }

    [HttpGet("download-result")]
    public async Task<IActionResult> DownloadResultAsync(
        [FromQuery] string sourceReferenceId,
        [FromQuery] Guid? transcriptionId,
        [FromQuery] string resultKey,
        [FromQuery] string language = "en")
    {
        if (string.IsNullOrWhiteSpace(sourceReferenceId) && !transcriptionId.HasValue)
        {
            return BadRequest(new { message = "sourceReferenceId or transcriptionId is required." });
        }

        if (string.IsNullOrWhiteSpace(resultKey))
        {
            return BadRequest(new { message = "resultKey is required." });
        }

        TranscriptionDto transcription;
        if (transcriptionId.HasValue)
        {
            transcription = await _transcriptionAppService.GetAsync(transcriptionId.Value);
        }
        else
        {
            transcription = await _transcriptionAppService.GetBySourceReferenceIdAsync(sourceReferenceId);
        }

        if (transcription == null)
        {
            return NotFound(new { message = "Transcription not found.", sourceReferenceId, transcriptionId });
        }

        var normalizedResultKey = NormalizeResultKey(resultKey);
        var transcriptDownload = TryResolveStoredDocumentDownload(transcription, normalizedResultKey);
        if (transcriptDownload.HasValue)
        {
            var (bytes, storedContentType, storedFileName) = transcriptDownload.Value;
            return File(bytes, storedContentType, storedFileName);
        }

        if (normalizedResultKey is "docx" or "txt" or "linkdocx" or "linktxt")
        {
            return UnprocessableEntity(new
            {
                message = "Download was not successful. Transcript text is unavailable.",
                sourceReferenceId,
                transcriptionId,
                resultKey
            });
        }

        var remoteUrl = ResolveResultUrl(transcription, resultKey);
        if (string.IsNullOrWhiteSpace(remoteUrl))
        {
            return NotFound(new { message = "Requested result link is not available.", sourceReferenceId, resultKey });
        }

        if (!Uri.TryCreate(remoteUrl, UriKind.Absolute, out var remoteUri) ||
            (remoteUri.Scheme != Uri.UriSchemeHttp && remoteUri.Scheme != Uri.UriSchemeHttps))
        {
            return BadRequest(new { message = "Invalid result URL.", sourceReferenceId, resultKey });
        }

        using var httpClient = CreateWipoClient();
        HttpResponseMessage response;

        try
        {
            response = await httpClient.GetAsync(remoteUri);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(
                ex,
                "Result file download failed. SourceReferenceId={SourceReferenceId}, ResultKey={ResultKey}, Url={Url}, Language={Language}",
                sourceReferenceId,
                resultKey,
                remoteUrl,
                language
            );
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                message = "Unable to download transcription result from upstream service.",
                sourceReferenceId,
                resultKey,
                details = ex.Message
            });
        }

        if (!response.IsSuccessStatusCode)
        {
            var details = await response.Content.ReadAsStringAsync();
            return StatusCode((int)response.StatusCode, new
            {
                message = "Upstream file download failed.",
                sourceReferenceId,
                resultKey,
                details = TruncateForLog(details)
            });
        }

        var contentType = response.Content.Headers.ContentType?.MediaType;
        if (string.IsNullOrWhiteSpace(contentType))
        {
            contentType = "application/octet-stream";
        }

        var fileName = TryResolveDownloadFileName(response, remoteUri, resultKey, transcription);
        var fileBytes = await response.Content.ReadAsByteArrayAsync();

        if (normalizedResultKey == "pdf" && !IsPdfContentType(contentType))
        {
            var upstreamText = DecodeResponseText(fileBytes, response.Content.Headers.ContentType?.CharSet);
            var plainText = HtmlToPlainText(upstreamText);

            if (!string.IsNullOrWhiteSpace(plainText))
            {
                var pdfBytes = BuildPdfBytesFromText(plainText);
                return File(pdfBytes, ResolveContentType("pdf"), BuildDownloadFileName(transcription, "pdf"));
            }
        }

        return File(fileBytes, contentType, fileName);
    }

    private static bool IsPdfContentType(string contentType)
    {
        return !string.IsNullOrWhiteSpace(contentType) &&
               contentType.Contains("application/pdf", StringComparison.OrdinalIgnoreCase);
    }

    private static string DecodeResponseText(byte[] bytes, string charset)
    {
        if (bytes == null || bytes.Length == 0)
        {
            return string.Empty;
        }

        try
        {
            if (!string.IsNullOrWhiteSpace(charset))
            {
                return Encoding.GetEncoding(charset).GetString(bytes);
            }
        }
        catch (ArgumentException)
        {
            // Fallback to UTF-8 below when the upstream charset is invalid/unknown.
        }

        return Encoding.UTF8.GetString(bytes);
    }

    private static string HtmlToPlainText(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        var withLineBreaks = Regex.Replace(html, "<(br|BR)\\s*/?>", "\n");
        withLineBreaks = Regex.Replace(withLineBreaks, "</(p|P|div|DIV|li|LI|h1|H2|H3|H4|H5|H6)>", "\n");
        var noTags = Regex.Replace(withLineBreaks, "<[^>]+>", " ");
        var decoded = WebUtility.HtmlDecode(noTags);
        var normalized = Regex.Replace(decoded ?? string.Empty, "[ \t]+", " ");

        return normalized
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Trim();
    }

    private HttpClient CreateWipoClient()
    {
        var client = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(60)
        };
        var raw = $"{WipoUsername}:{WipoPassword}";
        var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(raw));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", encoded);
        return client;
    }

    private static string TruncateForLog(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var compact = value.Replace("\r", " ").Replace("\n", " ");
        return compact.Length <= MaxWipoLogPayloadLength
            ? compact
            : compact[..MaxWipoLogPayloadLength] + "...";
    }

    private static string GetJsonStringProperty(JsonElement element, string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return string.Empty;
        }

        if (!element.TryGetProperty(propertyName, out var propertyValue))
        {
            return string.Empty;
        }

        return propertyValue.ValueKind == JsonValueKind.String
            ? propertyValue.GetString() ?? string.Empty
            : string.Empty;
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

    private static string GetTranscriptResultLink(JsonElement element, string propertyName)
    {
        var direct = GetJsonStringProperty(element, propertyName);
        if (!string.IsNullOrWhiteSpace(direct))
        {
            return direct;
        }

        if (element.ValueKind == JsonValueKind.Object &&
            element.TryGetProperty("transcript_results", out var transcriptResults) &&
            transcriptResults.ValueKind == JsonValueKind.Object)
        {
            return GetJsonStringProperty(transcriptResults, propertyName);
        }

        return string.Empty;
    }

    private static string ResolveResultUrl(TranscriptionDto transcription, string resultKey)
    {
        var normalized = NormalizeResultKey(resultKey);
        return normalized switch
        {
            "linkjson" or "json" => transcription.LinkJson,
            "linksrt" or "srt" => transcription.LinkSrt,
            "linkhtml" or "html" or "linthtml" => transcription.LinkHtml,
            "linktovideo" or "video" or "mp4" => transcription.LinkToVideo,
            "linktxt" or "txt" => transcription.LinkTxt,
            "linkdocx" or "docx" => transcription.LinkDocx,
            "pdf" => transcription.LinkHtml,
            "linkverbatimdocx" or "verbatimdocx" => transcription.LinkVerbatimDocx,
            _ => string.Empty
        };
    }

    private (byte[] bytes, string contentType, string fileName)? TryResolveStoredDocumentDownload(
        TranscriptionDto transcription,
        string normalizedResultKey)
    {
        var requestedExtension = normalizedResultKey switch
        {
            "linkdocx" or "docx" => "docx",
            "pdf" => "pdf",
            "linktxt" or "txt" => "txt",
            _ => string.Empty
        };

        if (string.IsNullOrWhiteSpace(requestedExtension))
        {
            return null;
        }

        var transcriptText = ExtractTranscriptTextFromStoredField(transcription.Transcript);
        if (!string.IsNullOrWhiteSpace(transcriptText))
        {
            var downloadableText = BuildEcowasTranscriptDownloadContent(transcriptText);
            var bytes = requestedExtension switch
            {
                "pdf" => BuildPdfBytesFromText(downloadableText),
                "docx" => BuildDocxBytesFromText(downloadableText),
                _ => Encoding.UTF8.GetBytes(downloadableText)
            };

            return (bytes, ResolveContentType(requestedExtension), BuildDownloadFileName(transcription, requestedExtension));
        }

        return null;
    }

    private string BuildEcowasTranscriptDownloadContent(string transcriptText)
    {
        var normalizedText = (transcriptText ?? string.Empty).Trim();

        return string.Join("\n", new[]
        {
            L["Transcription:DownloadHeaderTitle"],
            L["Transcription:DownloadHeaderSubtitle"],
            L["Transcription:DownloadHeaderOrganization"],
            L["Transcription:DownloadHeaderCopyright"],
            ".................................................",
            string.Empty,
            string.Empty,
            normalizedText,
            string.Empty,
            string.Empty,
            L["Transcription:DownloadSupportLabel"],
            L["Transcription:DownloadSupportEmail1"],
            // L["Transcription:DownloadSupportEmail2"],
            
        });
    }

    private static byte[] BuildPdfBytesFromText(string content)
    {
        QuestPDF.Settings.License = LicenseType.Community;

        return QuestPDF.Fluent.Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(24);
                    page.DefaultTextStyle(style => style.FontSize(11));

                    page.Content().Column(column =>
                    {
                        column.Spacing(4);
                        foreach (var line in SplitLinesPreserveBlank(content))
                        {
                            column.Item().Text(line);
                        }
                    });
                });
            })
            .GeneratePdf();
    }

    private static byte[] BuildDocxBytesFromText(string content)
    {
        using var memoryStream = new MemoryStream();
        using (var document = WordprocessingDocument.Create(memoryStream, WordprocessingDocumentType.Document, true))
        {
            var mainPart = document.AddMainDocumentPart();
            mainPart.Document = new DocumentFormat.OpenXml.Wordprocessing.Document();
            var body = new Body();

            foreach (var line in SplitLinesPreserveBlank(content))
            {
                var text = new Text(line) { Space = SpaceProcessingModeValues.Preserve };
                var run = new Run(text);
                body.AppendChild(new Paragraph(run));
            }

            mainPart.Document.AppendChild(body);
            mainPart.Document.Save();
        }

        return memoryStream.ToArray();
    }

    private static string[] SplitLinesPreserveBlank(string content)
    {
        return (content ?? string.Empty)
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n');
    }

    private static string ExtractTranscriptTextFromStoredField(string rawTranscript)
    {
        if (string.IsNullOrWhiteSpace(rawTranscript))
        {
            return string.Empty;
        }

        object current = rawTranscript;
        for (var depth = 0; depth < 3; depth++)
        {
            if (current is not string jsonText)
            {
                break;
            }

            var trimmed = jsonText.Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
            {
                return string.Empty;
            }

            try
            {
                current = JsonSerializer.Deserialize<JsonElement>(trimmed);
            }
            catch (JsonException)
            {
                return trimmed;
            }
        }

        if (current is not JsonElement element || element.ValueKind != JsonValueKind.Object)
        {
            return current?.ToString()?.Trim() ?? string.Empty;
        }

        var transcript = GetTranscriptTextFromJsonElement(element);
        return string.IsNullOrWhiteSpace(transcript)
            ? rawTranscript.Trim()
            : transcript.Trim();
    }

    private static string GetTranscriptTextFromJsonElement(JsonElement element)
    {
        if (element.TryGetProperty("transcript", out var transcriptValue) && transcriptValue.ValueKind == JsonValueKind.String)
        {
            return transcriptValue.GetString() ?? string.Empty;
        }

        if (element.TryGetProperty("result", out var resultValue) &&
            resultValue.ValueKind == JsonValueKind.Object &&
            resultValue.TryGetProperty("transcript", out var nestedTranscriptValue) &&
            nestedTranscriptValue.ValueKind == JsonValueKind.String)
        {
            return nestedTranscriptValue.GetString() ?? string.Empty;
        }

        if (element.TryGetProperty("results", out var resultsValue) &&
            resultsValue.ValueKind == JsonValueKind.Array &&
            resultsValue.GetArrayLength() > 0)
        {
            var first = resultsValue[0];
            if (first.ValueKind == JsonValueKind.Object &&
                first.TryGetProperty("transcript", out var firstTranscriptValue) &&
                firstTranscriptValue.ValueKind == JsonValueKind.String)
            {
                return firstTranscriptValue.GetString() ?? string.Empty;
            }
        }

        return string.Empty;
    }

    private static string BuildDownloadFileName(TranscriptionDto transcription, string extension)
    {
        var timestamp = (transcription.DateOfTranscription == default
            ? DateTime.UtcNow
            : transcription.DateOfTranscription).ToString("yyyyMMddHHmmss");

        var slug = string.IsNullOrWhiteSpace(transcription.Title)
            ? "transcription"
            : transcription.Title.Trim().ToLowerInvariant();

        // Normalize common typo variants users reported for default transcription title.
        slug = slug
            .Replace("transription", "transcription", StringComparison.OrdinalIgnoreCase)
            .Replace("transcriptiontion", "transcription", StringComparison.OrdinalIgnoreCase);

        var safeChars = slug.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray();
        slug = new string(safeChars).Trim('_');
        if (string.IsNullOrWhiteSpace(slug))
        {
            slug = "transcription";
        }

        var language = string.IsNullOrWhiteSpace(transcription.Language)
            ? "en"
            : transcription.Language.Trim().ToLowerInvariant();

        return $"{timestamp}-{slug}_{language}.{extension}";
    }

    private static string ResolveContentType(string extension)
    {
        return extension switch
        {
            "txt" => "text/plain",
            "docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            "pdf" => "application/pdf",
            _ => "application/octet-stream"
        };
    }

    private static string DeriveLinkToVideo(string explicitLinkToVideo, string linkJson, string linkHtml)
    {
        if (!string.IsNullOrWhiteSpace(explicitLinkToVideo))
        {
            return explicitLinkToVideo.Trim();
        }

        var candidate = string.IsNullOrWhiteSpace(linkJson) ? linkHtml : linkJson;
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return string.Empty;
        }

        var normalized = candidate.Trim();

        // Examples:
        // ..._xx_mp3_en.html -> ..._xx.mp3
        // ..._xx_webm_en.json -> ..._xx.webm
        normalized = Regex.Replace(
            normalized,
            @"_(?<lang>[a-z]{2})_(?<format>[a-z0-9]+)_[a-z]{2}\.(json|html)$",
            "_${lang}.${format}",
            RegexOptions.IgnoreCase
        );

        return normalized;
    }

    private static string NormalizeResultKey(string resultKey)
    {
        if (string.IsNullOrWhiteSpace(resultKey))
        {
            return string.Empty;
        }

        var trimmed = resultKey.Trim().ToLowerInvariant();
        var chars = trimmed.Where(char.IsLetterOrDigit).ToArray();
        return new string(chars);
    }

    private static string TryResolveDownloadFileName(HttpResponseMessage response, Uri remoteUri, string resultKey, TranscriptionDto transcription = null)
    {
        var normalizedResultKey = NormalizeResultKey(resultKey);

        if (transcription != null && (normalizedResultKey is "docx" or "pdf" or "txt" or "linkdocx" or "linktxt"))
        {
            var extension = normalizedResultKey switch
            {
                "linkdocx" => "docx",
                "linktxt" => "txt",
                _ => normalizedResultKey
            };

            return BuildDownloadFileName(transcription, extension);
        }

        var fromHeader = response.Content.Headers.ContentDisposition?.FileNameStar
            ?? response.Content.Headers.ContentDisposition?.FileName;
        if (!string.IsNullOrWhiteSpace(fromHeader))
        {
            return fromHeader.Trim('"');
        }

        var fromPath = Path.GetFileName(remoteUri.LocalPath);
        if (!string.IsNullOrWhiteSpace(fromPath))
        {
            return fromPath;
        }

        if (transcription != null)
        {
            var ext = string.IsNullOrWhiteSpace(normalizedResultKey) ? "bin" : normalizedResultKey;
            return BuildDownloadFileName(transcription, ext);
        }

        return $"transcription-{resultKey}.bin";
    }

    private static string ResolveSafeSubDirectory(string directoryHint)
    {
        if (string.IsNullOrWhiteSpace(directoryHint))
        {
            return string.Empty;
        }

        // Keep only the last segment to avoid path traversal and absolute paths.
        var normalized = directoryHint.Replace('\\', '/').Trim('/');
        var segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0)
        {
            return string.Empty;
        }

        var leaf = segments[^1];
        foreach (var invalid in Path.GetInvalidFileNameChars())
        {
            leaf = leaf.Replace(invalid, '_');
        }

        return leaf;
    }

    private static string NormalizeExtension(string format, string originalFileName)
    {
        if (!string.IsNullOrWhiteSpace(format))
        {
            var f = format.Trim().Trim('.').ToLowerInvariant();
            if (f is "mp4" or "mp3" or "webm" or "ogg" or "mov")
            {
                return f;
            }
        }

        var ext = Path.GetExtension(originalFileName).TrimStart('.').ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(ext))
        {
            return ext;
        }

        return "webm";
    }

    private static string NormalizeDocumentExtension(string fileNameOrExtension)
    {
        if (string.IsNullOrWhiteSpace(fileNameOrExtension))
        {
            return string.Empty;
        }

        var extension = fileNameOrExtension.Trim();
        extension = extension.StartsWith(".", StringComparison.Ordinal) ? extension[1..] : extension;

        if (extension.Contains('.'))
        {
            extension = Path.GetExtension(extension).TrimStart('.');
        }

        return extension.Trim().ToLowerInvariant();
    }

    private static async Task<byte[]> ReadFileBytesAsync(IFormFile file)
    {
        if (file == null || file.Length <= 0)
        {
            return Array.Empty<byte>();
        }

        await using var memoryStream = new MemoryStream();
        await file.CopyToAsync(memoryStream);
        return memoryStream.ToArray();
    }

    private static async Task<string> SaveQueuedSubmissionFileAsync(IFormFile file, string sourceReferenceId, string inputFormat)
    {
        var queueDirectory = Path.Combine(SaveRootPath, QueuedSubmissionSubDirectory);
        Directory.CreateDirectory(queueDirectory);

        var extension = string.IsNullOrWhiteSpace(inputFormat)
            ? NormalizeExtension(null, file.FileName)
            : NormalizeExtension(inputFormat, file.FileName);

        var safeFileName = $"{sourceReferenceId}_{DateTime.UtcNow:yyyyMMddHHmmssfff}.{extension}";
        var fullPath = Path.Combine(queueDirectory, safeFileName);

        await using var stream = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None);
        await file.CopyToAsync(stream);

        return fullPath;
    }

    private static InputSource ParseInputSource(string transcriptionMode)
    {
        return string.Equals(transcriptionMode, "record", StringComparison.OrdinalIgnoreCase)
            ? InputSource.Recording
            : InputSource.Upload;
    }

    private static bool IsCompletedStatus(string status, double? percent = null)
    {
        if (percent.HasValue && percent.Value >= 100)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(status))
       
        {
            return false;
        }

        var normalized = status.Trim().ToLowerInvariant();
        return normalized is "finished" or "done" or "completed" or "success" or "successful" or "succeeded";
    }

    private static double? GetJsonNumberProperty(JsonElement element, string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (!element.TryGetProperty(propertyName, out var value))
        {
                       return null;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var numberValue))
        {
            return numberValue;
        }

        if (value.ValueKind == JsonValueKind.String &&
            double.TryParse(value.GetString(), out var stringValue))
               {
            return stringValue;
        }

        return null;
    }

    private async Task<PendingTranscriptionCacheItem> GetPendingTranscriptionAsync(string sourceReferenceId)
    {
        if (string.IsNullOrWhiteSpace(sourceReferenceId))
        {
            return null;
        }

        var cacheKey = GetPendingTranscriptionCacheKey(sourceReferenceId);
        var json = await _distributedCache.GetStringAsync(cacheKey);
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<PendingTranscriptionCacheItem>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task SetPendingTranscriptionAsync(PendingTranscriptionCacheItem item)
    {
        if (item == null || string.IsNullOrWhiteSpace(item.SourceReferenceId))
       
        {
            return;
        }

        var cacheKey = GetPendingTranscriptionCacheKey(item.SourceReferenceId);
        var json = JsonSerializer.Serialize(item);
        await _distributedCache.SetStringAsync(cacheKey, json, PendingTranscriptionCacheOptions);
    }

    private async Task RemovePendingTranscriptionAsync(string sourceReferenceId)
    {
        if (string.IsNullOrWhiteSpace(sourceReferenceId))
        {
            return;
        }

        var cacheKey = GetPendingTranscriptionCacheKey(sourceReferenceId);
        await _distributedCache.RemoveAsync(cacheKey);
    }

    private static string GetPendingTranscriptionCacheKey(string sourceReferenceId)
    {
        return PendingTranscriptionCacheKeyPrefix + sourceReferenceId.Trim();
    }

    private static string NormalizeSourceReferenceIdOrNull(string sourceReferenceId)
    {
        if (string.IsNullOrWhiteSpace(sourceReferenceId))
        {
            return null;
        }

        var normalized = sourceReferenceId.Trim();
        return Guid.TryParse(normalized, out var guid)
            ? guid.ToString("D")
            : null;
    }

    public class SaveRecordingInput
    {
        [FromForm(Name = "file")]
        public IFormFile File { get; set; }

        [FromForm(Name = "directoryHint")]
        public string DirectoryHint { get; set; }

        [FromForm(Name = "format")]
        public string Format { get; set; }
    }

    public class SubmitToWipoInput
    {
        [FromForm(Name = "transcriptionId")]
        public Guid? TranscriptionId { get; set; }

        [FromForm(Name = "title")]
        public string Title { get; set; }

        [FromForm(Name = "description")]
        public string Description { get; set; }

        [FromForm(Name = "isPublic")]
        public bool IsPublic { get; set; }

        [FromForm(Name = "publishedToWebCast")]
        public bool PublishedToWebCast { get; set; }

        [FromForm(Name = "dateOfTranscription")]
        public DateTime? DateOfTranscription { get; set; }

        [FromForm(Name = "eventDate")]
        public DateTime? EventDate { get; set; }

        [FromForm(Name = "inputSource")]
        public InputSource InputSource { get; set; } = InputSource.Upload;

        [FromForm(Name = "file")]
        public IFormFile File { get; set; }

        [FromForm(Name = "sourceReferenceId")]
        public string SourceReferenceId { get; set; }

        [FromForm(Name = "transcript")]
        public string Transcript { get; set; }

        [FromForm(Name = "language")]
        public string Language { get; set; }

        [FromForm(Name = "inputFormat")]
        public string InputFormat { get; set; }
    }

    public class SaveTranscriptionInfoInput
    {
        public Guid? TranscriptionId { get; set; }
        public string SourceReferenceId { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public DateTime? DateOfTranscription { get; set; }
        public DateTime? EventDate { get; set; }
        public string Language { get; set; }
        public string TranscriptionMode { get; set; }
        public string DocumentSetUrl { get; set; }
        public string MediaFile { get; set; }
        public string InputFormat { get; set; }
        public string Status { get; set; }
        public bool IsPublic { get; set; }
        public bool PublishedToWebCast { get; set; }
        public string Transcript { get; set; }
        public string LinkJson { get; set; }
        public string LinkHtml { get; set; }
        public string LinkToVideo { get; set; }
    }

    public class SaveTranscriptInput
    {
        public string SourceReferenceId { get; set; }
        public string Transcript { get; set; } = string.Empty;
    }

    public class PendingTranscriptionCacheItem
    {
        public Guid? TranscriptionId { get; set; }
        public string SourceReferenceId { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public bool IsPublic { get; set; }
        public bool PublishedToWebCast { get; set; }
        public DateTime? DateOfTranscription { get; set; }
        public DateTime? EventDate { get; set; }
        public string MediaFile { get; set; }
        public string Language { get; set; }
        public string InputFormat { get; set; }
        // Do not retain raw uploaded document bytes in app memory or Redis.
        // Large payloads can exceed the distributed cache protocol limits.
        [System.Text.Json.Serialization.JsonIgnore]
        public byte[] DocumentData { get; set; }
        public string DocumentExtension { get; set; }
        public string Status { get; set; }
        public InputSource InputSource { get; set; }
        public string Transcript { get; set; }
        public string LinkJson { get; set; }
        public string LinkSrt { get; set; }
        public string LinkHtml { get; set; }
        public string LinkToVideo { get; set; }
        public string LinkTxt { get; set; }
        public string LinkDocx { get; set; }
        public string LinkVerbatimDocx { get; set; }
        public string WipoUploadResponseRaw { get; set; }
        public string WipoStatusResponseRaw { get; set; }
        public double? Percentage { get; set; }
        public DateTime LastUpdatedUtc { get; set; }
    }
}
