namespace ResourceryPlatformWorkflow.Workflow.Summarization;

public class AzureOpenAIReportOptions
{
    public const string SectionName = "Azure:OpenAI:Report";

    public string Endpoint { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string Deployment { get; set; } = string.Empty;
    public string ApiVersion { get; set; } = "2024-10-21";
    public int MaxTranscriptCharacters { get; set; } = 120000;
    public int MaxSampleCharactersPerFile { get; set; } = 12000;
}
