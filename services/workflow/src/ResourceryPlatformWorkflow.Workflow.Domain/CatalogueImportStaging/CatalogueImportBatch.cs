using System;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace ResourceryPlatformWorkflow.Workflow.CatalogueImportStaging;

public class CatalogueImportBatch : CreationAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public string FileHash { get; private set; } = null!;
    public int SchemaVersion { get; private set; }
    public byte[] WorkbookContent { get; private set; } = null!;
    public string IssuesJson { get; private set; } = null!;
    public int RowCount { get; private set; }

    protected CatalogueImportBatch() { }

    public CatalogueImportBatch(Guid id, Guid? tenantId, string fileHash, int schemaVersion, byte[] workbookContent, string issuesJson, int rowCount) : base(id)
    {
        if (tenantId == Guid.Empty) throw new ArgumentException("Empty tenant ID is reserved for host scope.", nameof(tenantId));
        TenantId = tenantId;
        TenantScopeId = tenantId ?? Guid.Empty;
        FileHash = fileHash;
        SchemaVersion = schemaVersion > 0 ? schemaVersion : throw new ArgumentOutOfRangeException(nameof(schemaVersion));
        WorkbookContent = workbookContent;
        IssuesJson = issuesJson;
        RowCount = rowCount;
    }
}

public class CatalogueImportRow : Entity<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public Guid BatchId { get; private set; }
    public int Ordinal { get; private set; }
    public string Sheet { get; private set; } = null!;
    public long SourceRow { get; private set; }
    public string PayloadJson { get; private set; } = null!;
    public string IssuesJson { get; private set; } = null!;

    protected CatalogueImportRow() { }

    public CatalogueImportRow(Guid id, Guid? tenantId, Guid batchId, int ordinal, string sheet, long sourceRow, string payloadJson, string issuesJson) : base(id)
    {
        if (tenantId == Guid.Empty) throw new ArgumentException("Empty tenant ID is reserved for host scope.", nameof(tenantId));
        TenantId = tenantId;
        TenantScopeId = tenantId ?? Guid.Empty;
        BatchId = batchId;
        Ordinal = ordinal;
        Sheet = sheet;
        SourceRow = sourceRow;
        PayloadJson = payloadJson;
        IssuesJson = issuesJson;
    }
}