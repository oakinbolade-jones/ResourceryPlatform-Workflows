using System.Collections.Generic;

namespace ResourceryPlatformWorkflow.Workflow.Summarization.Dtos;

public class ReportSampleFileDto
{
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public string ExtractedText { get; set; } = string.Empty;
}

public class GenerateReportInputDto
{
    public string Prompt { get; set; } = string.Empty;
    public string Transcript { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string Translation { get; set; } = string.Empty;
    public string Title { get; set; } = "Transcription Report";
    public string Language { get; set; } = "en";
    public string DetailLevel { get; set; } = "Detailed";
    public string ReportType { get; set; } = "Meeting Report";
    public List<ReportSampleFileDto> SampleFiles { get; set; } = new();
}

public class GenerateReportResultDto
{
    public string ReportHtml { get; set; } = string.Empty;
    public string ReportText { get; set; } = string.Empty;
}
