using Volo.Abp.DependencyInjection;
using Volo.Abp.EventBus.Distributed;

namespace ResourceryPlatformWorkflow.Mailing;

public class MailingEventHandler : IDistributedEventHandler<MailRequestedEto>, ITransientDependency
{
    private readonly MailDeliveryService _mailDeliveryService;

    public MailingEventHandler(MailDeliveryService mailDeliveryService)
    {
        _mailDeliveryService = mailDeliveryService;
    }

    public Task HandleEventAsync(MailRequestedEto eventData)
    {
        return _mailDeliveryService.SendAsync(eventData);
    }
}
