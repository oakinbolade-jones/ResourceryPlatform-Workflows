using System;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace ResourceryPlatformWorkflow.Workflow.IncomingCorrespondences;

// A durable, unassigned work item. Creation is the only supported event in this slice.
// It is not a legacy ServiceWorkflowTask and cannot authorize an action by itself.
public class CorrespondenceSubmissionReviewTask : CreationAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public Guid CorrespondenceId { get; private set; }
    public long Revision { get; private set; }

    protected CorrespondenceSubmissionReviewTask() { }

    public CorrespondenceSubmissionReviewTask(Guid id, ICurrentTenant tenant, IncomingCorrespondenceRecord record)
        : base(IncomingCorrespondenceRecord.RequiredId(id, nameof(id)))
    {
        ArgumentNullException.ThrowIfNull(tenant);
        ArgumentNullException.ThrowIfNull(record);
        if (!tenant.Id.HasValue || tenant.Id == Guid.Empty || record.TenantId != tenant.Id ||
            record.TenantScopeId != tenant.Id || record.IsDeleted)
            throw new ArgumentException("A non-deleted correspondence in the current tenant is required.", nameof(record));
        TenantId = tenant.Id;
        TenantScopeId = tenant.Id.Value;
        CorrespondenceId = IncomingCorrespondenceRecord.RequiredId(record.Id, nameof(record));
        Revision = 0;
    }
}