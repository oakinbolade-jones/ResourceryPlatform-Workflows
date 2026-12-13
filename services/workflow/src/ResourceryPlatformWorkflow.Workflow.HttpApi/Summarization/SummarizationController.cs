using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UglyToad.PdfPig;
using Volo.Abp;
using ResourceryPlatformWorkflow.Workflow.Summarization.Dtos;

namespace ResourceryPlatformWorkflow.Workflow.Summarization;

[Area(WorkflowRemoteServiceConsts.ModuleName)]
[RemoteService(Name = WorkflowRemoteServiceConsts.RemoteServiceName)]
[ApiExplorerSettings(IgnoreApi = false)]
[ApiController]
[Route("api/workflow/summarization")]
public class SummarizationController(
    ISummarizationAppService appService,
    IReportGenerationService reportGenerationService)
    : WorkflowController,
        ISummarizationAppService
{
    private readonly ISummarizationAppService _appService = appService;
    private readonly IReportGenerationService _reportGenerationService = reportGenerationService;

    [HttpPost("summarize")]
    public Task<MeetingSummaryDto> SummarizeAsync(SummarizeTranscriptInputDto input)
    {
        return _appService.SummarizeAsync(input);
    }

    [HttpPost("report")]
    [Consumes("multipart/form-data")]
    [RequestFormLimits(MultipartBodyLengthLimit = 26214400)]
    public async Task<GenerateReportResultDto> GenerateReportAsync([FromForm] ReportGenerationFormInput input)
    {
        var sampleFiles = new List<ReportSampleFileDto>();

        foreach (var file in input.Files ?? new List<IFormFile>())
        {
            if (file == null || file.Length == 0) continue;

            var extractedText = await ExtractFileTextAsync(file);
            sampleFiles.Add(new ReportSampleFileDto
            {
                FileName = file.FileName,
                ContentType = file.ContentType ?? string.Empty,
                ExtractedText = extractedText,
            });
        }

        var reportInput = new GenerateReportInputDto
        {
            Prompt = input.Prompt ?? string.Empty,
            Transcript = input.Transcript ?? string.Empty,
            Summary = input.Summary ?? string.Empty,
            Translation = input.Translation ?? string.Empty,
            Title = input.Title ?? "Transcription Report",
            Language = input.Language ?? "en",
            DetailLevel = input.DetailLevel ?? "Detailed",
            ReportType = input.ReportType ?? "Meeting Report",
            SampleFiles = sampleFiles,
        };

        return await _reportGenerationService.GenerateAsync(reportInput);
    }

    private static async Task<string> ExtractFileTextAsync(IFormFile file)
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();

        if (extension is ".txt" or ".md" or ".csv")
        {
            using var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            return await reader.ReadToEndAsync();
        }

        if (extension == ".docx")
        {
            using var stream = file.OpenReadStream();
            using var document = WordprocessingDocument.Open(stream, false);
            var body = document.MainDocumentPart?.Document?.Body;
            if (body == null) return string.Empty;

            var paragraphs = body.Descendants<Paragraph>()
                .Select(paragraph => paragraph.InnerText)
                .Where(text => !string.IsNullOrWhiteSpace(text));

            return string.Join(Environment.NewLine, paragraphs);
        }

        if (extension == ".pdf")
        {
            using var stream = file.OpenReadStream();
            using var pdf = PdfDocument.Open(stream);
            var pages = pdf.GetPages().Select(page => page.Text);
            return string.Join(Environment.NewLine, pages);
        }

        return $"[Unsupported sample file type: {file.FileName}]";
    }

    public class ReportGenerationFormInput
    {
        [FromForm(Name = "prompt")]
        public string Prompt { get; set; } = string.Empty;

        [FromForm(Name = "transcript")]
        public string Transcript { get; set; } = string.Empty;

        [FromForm(Name = "summary")]
        public string Summary { get; set; } = string.Empty;

        [FromForm(Name = "translation")]
        public string Translation { get; set; } = string.Empty;

        [FromForm(Name = "title")]
        public string Title { get; set; } = "Transcription Report";

        [FromForm(Name = "language")]
        public string Language { get; set; } = "en";

        [FromForm(Name = "detailLevel")]
        public string DetailLevel { get; set; } = "Detailed";

        [FromForm(Name = "reportType")]
        public string ReportType { get; set; } = "Meeting Report";

        [FromForm(Name = "files")]
        public List<IFormFile> Files { get; set; } = new();
    }
}
