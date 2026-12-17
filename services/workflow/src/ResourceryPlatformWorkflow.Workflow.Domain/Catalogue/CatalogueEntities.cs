using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace ResourceryPlatformWorkflow.Workflow.Catalogue;

// Scope is resolved from the ambient tenant, never from an import row.
internal static class CatalogueScope
{
    public static (Guid? TenantId, Guid ScopeId) From(ICurrentTenant tenant)
    {
        ArgumentNullException.ThrowIfNull(tenant);
        var id = tenant.Id;
        if (id == Guid.Empty) throw new ArgumentException("The host sentinel is not a tenant ID.", nameof(tenant));
        return (id, id ?? Guid.Empty);
    }

    public static string Key(string value, int maxLength) =>
        Check.NotNullOrWhiteSpace(value, nameof(value), maxLength).Trim().ToLowerInvariant();
    public static string Text(string value, int maxLength) => Check.NotNullOrWhiteSpace(value, nameof(value), maxLength).Trim();
    public static Guid Id(Guid value) => value != Guid.Empty ? value : throw new ArgumentException("An identifier is required.");
}

public class LocalizationResource : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public string ResourceKey { get; private set; }
    public string ResourceKind { get; private set; }
    public bool IsLocked { get; private set; }
    protected LocalizationResource() { }
    public LocalizationResource(Guid id, ICurrentTenant tenant, string resourceKey, string resourceKind) : base(CatalogueScope.Id(id))
    { (TenantId, TenantScopeId) = CatalogueScope.From(tenant); ResourceKey = CatalogueScope.Key(resourceKey, 256); ResourceKind = CatalogueScope.Text(resourceKind, 32); }
}

public class LocalizationEntry : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public string ResourceKey { get; private set; }
    public string Culture { get; private set; }
    public string Value { get; private set; }
    protected LocalizationEntry() { }
    public LocalizationEntry(Guid id, ICurrentTenant tenant, string resourceKey, string culture, string value) : base(CatalogueScope.Id(id))
    {
        (TenantId, TenantScopeId) = CatalogueScope.From(tenant); ResourceKey = CatalogueScope.Key(resourceKey, 256);
        Culture = CatalogueScope.Key(culture, 5);
        if (Culture is not ("en" or "fr" or "pt")) throw new ArgumentException("Unsupported culture.", nameof(culture));
        Value = Check.NotNullOrWhiteSpace(value, nameof(value));
    }
}

public class CatalogService : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public string Code { get; private set; }
    public string TitleKey { get; private set; }
    public string ActivitiesKey { get; private set; }
    public Guid OrganizationUnitId { get; private set; }
    public Guid? SlaPolicyId { get; private set; }
    public bool IsActive { get; private set; }
    public int DisplayOrder { get; private set; }
    public Guid? LegacyServiceId { get; private set; }
    public byte[] RowVersion { get; private set; }
    protected CatalogService() { }
    // New services are inactive until a future, authorized activation workflow validates Identity and English text.
    public CatalogService(Guid id, ICurrentTenant tenant, string code, string titleKey, string activitiesKey, Guid organizationUnitId, int displayOrder, Guid? legacyServiceId = null, Guid? slaPolicyId = null) : base(CatalogueScope.Id(id))
    {
        (TenantId, TenantScopeId) = CatalogueScope.From(tenant); Code = CatalogueScope.Key(code, 128);
        TitleKey = CatalogueScope.Key(titleKey, 256); ActivitiesKey = CatalogueScope.Key(activitiesKey, 256);
        OrganizationUnitId = CatalogueScope.Id(organizationUnitId);
        if (displayOrder < 1) throw new ArgumentOutOfRangeException(nameof(displayOrder));
        if (legacyServiceId == Guid.Empty) throw new ArgumentException("Invalid legacy ID.", nameof(legacyServiceId));
        if (slaPolicyId == Guid.Empty) throw new ArgumentException("Invalid SLA policy ID.", nameof(slaPolicyId));
        SlaPolicyId = slaPolicyId;
        DisplayOrder = displayOrder; LegacyServiceId = legacyServiceId;
    }
}

public class ServiceOutcome : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public Guid ServiceId { get; private set; }
    public string LocalizationKey { get; private set; }
    public int SortOrder { get; private set; }
    protected ServiceOutcome() { }
    public ServiceOutcome(Guid id, ICurrentTenant tenant, Guid serviceId, string localizationKey, int sortOrder) : base(CatalogueScope.Id(id))
    { (TenantId, TenantScopeId) = CatalogueScope.From(tenant); ServiceId = CatalogueScope.Id(serviceId); LocalizationKey = CatalogueScope.Key(localizationKey, 256); SortOrder = sortOrder > 0 ? sortOrder : throw new ArgumentOutOfRangeException(nameof(sortOrder)); }
}

public class ServiceDetail : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public Guid ServiceId { get; private set; }
    public string LocalizationKey { get; private set; }
    public int SortOrder { get; private set; }
    protected ServiceDetail() { }
    public ServiceDetail(Guid id, ICurrentTenant tenant, Guid serviceId, string localizationKey, int sortOrder) : base(CatalogueScope.Id(id))
    { (TenantId, TenantScopeId) = CatalogueScope.From(tenant); ServiceId = CatalogueScope.Id(serviceId); LocalizationKey = CatalogueScope.Key(localizationKey, 256); SortOrder = sortOrder > 0 ? sortOrder : throw new ArgumentOutOfRangeException(nameof(sortOrder)); }
}

public class SourceDocument : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public string DocumentName { get; private set; }
    public string ContentHash { get; private set; }
    public string DocumentVersion { get; private set; }
    public string StorageReference { get; private set; }
    protected SourceDocument() { }
    public SourceDocument(Guid id, ICurrentTenant tenant, string documentName, string contentHash = null, string documentVersion = null, string storageReference = null) : base(CatalogueScope.Id(id))
    { (TenantId, TenantScopeId) = CatalogueScope.From(tenant); DocumentName = CatalogueScope.Text(documentName, 255); ContentHash = contentHash; DocumentVersion = documentVersion; StorageReference = storageReference; }
}

public class SourceReference : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public Guid SourceDocumentId { get; private set; }
    public int? PageStart { get; private set; }
    public int? PageEnd { get; private set; }
    public string Section { get; private set; }
    public string Notes { get; private set; }
    public SourceValidationStatus ValidationStatus { get; private set; }
    protected SourceReference() { }
    public SourceReference(Guid id, ICurrentTenant tenant, Guid sourceDocumentId, int? pageStart = null, int? pageEnd = null, string section = null, string notes = null) : base(CatalogueScope.Id(id))
    {
        (TenantId, TenantScopeId) = CatalogueScope.From(tenant); SourceDocumentId = CatalogueScope.Id(sourceDocumentId);
        if (pageStart < 1 || (pageEnd.HasValue && (!pageStart.HasValue || pageEnd < pageStart))) throw new ArgumentException("Invalid page range.");
        PageStart = pageStart; PageEnd = pageEnd; Section = section; Notes = notes; ValidationStatus = SourceValidationStatus.Unreviewed;
    }
}

public class ServiceSourceReference : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public Guid ServiceId { get; private set; }
    public Guid SourceReferenceId { get; private set; }
    protected ServiceSourceReference() { }
    public ServiceSourceReference(Guid id, ICurrentTenant tenant, Guid serviceId, Guid sourceReferenceId) : base(CatalogueScope.Id(id))
    { (TenantId, TenantScopeId) = CatalogueScope.From(tenant); ServiceId = CatalogueScope.Id(serviceId); SourceReferenceId = CatalogueScope.Id(sourceReferenceId); }
}

public class OutcomeSourceReference : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public Guid OutcomeId { get; private set; }
    public Guid SourceReferenceId { get; private set; }
    protected OutcomeSourceReference() { }
    public OutcomeSourceReference(Guid id, ICurrentTenant tenant, Guid outcomeId, Guid sourceReferenceId) : base(CatalogueScope.Id(id))
    { (TenantId, TenantScopeId) = CatalogueScope.From(tenant); OutcomeId = CatalogueScope.Id(outcomeId); SourceReferenceId = CatalogueScope.Id(sourceReferenceId); }
}

public class DetailSourceReference : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public Guid DetailId { get; private set; }
    public Guid SourceReferenceId { get; private set; }
    protected DetailSourceReference() { }
    public DetailSourceReference(Guid id, ICurrentTenant tenant, Guid detailId, Guid sourceReferenceId) : base(CatalogueScope.Id(id))
    { (TenantId, TenantScopeId) = CatalogueScope.From(tenant); DetailId = CatalogueScope.Id(detailId); SourceReferenceId = CatalogueScope.Id(sourceReferenceId); }
}