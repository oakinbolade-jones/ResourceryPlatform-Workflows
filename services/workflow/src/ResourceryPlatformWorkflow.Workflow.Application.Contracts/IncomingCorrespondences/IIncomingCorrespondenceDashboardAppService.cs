using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Application.Services;

namespace ResourceryPlatformWorkflow.Workflow.IncomingCorrespondences;

/// <summary>Administrator monitoring of existing correspondence submissions.</summary>
[RemoteService(IsEnabled = false)]
public interface IIncomingCorrespondenceDashboardAppService : IApplicationService
{
    Task<CorrespondenceDashboardResponse> GetListAsync(int skipCount = 0);
}