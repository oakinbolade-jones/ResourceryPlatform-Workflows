using Volo.Abp.Application.Dtos;

namespace ResourceryPlatformWorkflow.Workflow.Transcriptions;

public class GetTranscriptionListInput : PagedAndSortedResultRequestDto
{
    public string? Title { get; set; }

    public string? DateFrom { get; set; }

    public string? DateTo { get; set; }
}
