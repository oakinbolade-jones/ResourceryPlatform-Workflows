using System;
using ResourceryPlatformWorkflow.Workflow.Requests;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace ResourceryPlatformWorkflow.Workflow.IncomingCorrespondences;

// Persistence only. The caller must load the request in its authorized unit of work.
public class IncomingCorrespondenceRecord : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public Guid RequestId { get; private set; }

    protected IncomingCorrespondenceRecord() { }

    public IncomingCorrespondenceRecord(Guid id, ICurrentTenant tenant, Request request) : base(RequiredId(id, nameof(id)))
    {
        ArgumentNullException.ThrowIfNull(tenant);
        ArgumentNullException.ThrowIfNull(request);
        if (tenant.Id == Guid.Empty || request.TenantId != tenant.Id)
            throw new ArgumentException("The request must belong to the current tenant or host.", nameof(request));
        if (request.IsDeleted || request.RequestType != RequestType.IncommingCorrespondence)
            throw new ArgumentException("A non-deleted incoming correspondence request is required.", nameof(request));

        TenantId = tenant.Id;
        TenantScopeId = tenant.Id ?? Guid.Empty;
        RequestId = RequiredId(request.Id, nameof(request));
    }

    internal static Guid RequiredId(Guid id, string name) => id != Guid.Empty
        ? id : throw new ArgumentException("An ID is required.", name);
}