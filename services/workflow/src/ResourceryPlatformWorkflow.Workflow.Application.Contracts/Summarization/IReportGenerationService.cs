using System.Threading;
using System.Threading.Tasks;
using ResourceryPlatformWorkflow.Workflow.Summarization.Dtos;

namespace ResourceryPlatformWorkflow.Workflow.Summarization;

public interface IReportGenerationService
{
    Task<GenerateReportResultDto> GenerateAsync(
        GenerateReportInputDto input,
        CancellationToken cancellationToken = default);
}
