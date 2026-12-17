using System;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Application.Services;

namespace ResourceryPlatformWorkflow.Workflow.IncomingCorrespondences;

[RemoteService(IsEnabled = false)]
public interface IIncomingCorrespondenceAppService : IApplicationService
{
    Task<IncomingCorrespondenceListResponse> GetListAsync(int skipCount = 0);
    Task<IncomingCorrespondenceResponse> GetAsync(Guid id, int skipCount = 0);
    Task<IncomingCorrespondenceDiscoveryResponse> GetByRequestAsync(Guid requestId);
    Task<CorrespondenceSubmissionReviewTaskResponse> GetSubmissionReviewTaskAsync(Guid id);
    Task<IncomingCorrespondenceDiscoveryResponse> SubmitAsync(SubmitIncomingCorrespondenceRequest input);
}