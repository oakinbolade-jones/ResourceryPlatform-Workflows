using System;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace ResourceryPlatformWorkflow.Workflow.IncomingCorrespondences;

// An audit-recorded instruction, not a signature, approval, or proof of dispatch.
public class CorrespondenceMinuteEntry : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public const int MaxTextLength = 4096;
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public Guid CorrespondenceId { get; private set; }
    public string Text { get; private set; }

    protected CorrespondenceMinuteEntry() { }

    public CorrespondenceMinuteEntry(Guid id, ICurrentTenant tenant, IncomingCorrespondenceRecord correspondence, string text)
        : base(IncomingCorrespondenceRecord.RequiredId(id, nameof(id)))
    {
        ArgumentNullException.ThrowIfNull(tenant);
        ArgumentNullException.ThrowIfNull(correspondence);
        if (tenant.Id == Guid.Empty || correspondence.TenantId != tenant.Id || correspondence.IsDeleted)
            throw new ArgumentException("The correspondence must belong to the current tenant or host and not be deleted.", nameof(correspondence));
        if (string.IsNullOrWhiteSpace(text) || text.Trim().Length > MaxTextLength)
            throw new ArgumentException("A non-empty minute within the length limit is required.", nameof(text));

        TenantId = tenant.Id;
        TenantScopeId = tenant.Id ?? Guid.Empty;
        CorrespondenceId = IncomingCorrespondenceRecord.RequiredId(correspondence.Id, nameof(correspondence));
        Text = text.Trim();
    }
}