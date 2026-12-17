using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ResourceryPlatformWorkflow.Workflow.Catalogue;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.EntityFrameworkCore.Modeling;
using Volo.Abp.MultiTenancy;

namespace ResourceryPlatformWorkflow.Workflow.EntityFrameworkCore;

internal static class CatalogueModelConfiguration
{
    private const string KeyCollation = "Latin1_General_100_BIN2";
    private const string ScopeCheck = "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')";

    private static EntityTypeBuilder<T> Entity<T>(ModelBuilder model, string table) where T : FullAuditedAggregateRoot<Guid>, IMultiTenant
    {
        var b = model.Entity<T>();
        b.ToTable(WorkflowDbProperties.DbTablePrefix + table, WorkflowDbProperties.DbSchema,
            t => t.HasCheckConstraint("CK_" + table + "_Scope", ScopeCheck));
        b.ConfigureByConvention();
        b.ConfigureMultiTenant();
        b.HasKey("Id");
        b.HasAlternateKey("TenantScopeId", "Id");
        return b;
    }

    private static void Key<T>(EntityTypeBuilder<T> b, string name, int length) where T : class =>
        b.Property<string>(name).HasMaxLength(length).UseCollation(KeyCollation).IsRequired();

    private static void Resource<T>(EntityTypeBuilder<T> b, string key) where T : class =>
        b.HasOne<LocalizationResource>().WithMany().HasForeignKey("TenantScopeId", key)
            .HasPrincipalKey("TenantScopeId", "ResourceKey").OnDelete(DeleteBehavior.Restrict);

    private static void Reference<T, TPrincipal>(EntityTypeBuilder<T> b, string foreignKey) where T : class where TPrincipal : class =>
        b.HasOne<TPrincipal>().WithMany().HasForeignKey("TenantScopeId", foreignKey)
            .HasPrincipalKey("TenantScopeId", "Id").OnDelete(DeleteBehavior.Restrict);

    private static void Check<T>(EntityTypeBuilder<T> b, string table, string name, string sql) where T : class =>
        b.ToTable(WorkflowDbProperties.DbTablePrefix + table, WorkflowDbProperties.DbSchema, t => t.HasCheckConstraint("CK_" + table + "_" + name, sql));

    public static void ConfigureCatalogue(this ModelBuilder model)
    {
        var resource = Entity<LocalizationResource>(model, "WfLocalizationResources");
        Key(resource, nameof(LocalizationResource.ResourceKey), 256);
        resource.Property(x => x.ResourceKind).HasMaxLength(32).IsRequired();
        resource.HasAlternateKey(x => new { x.TenantScopeId, x.ResourceKey });
        Check(resource, "WfLocalizationResources", "Key", "LEN(LTRIM(RTRIM([ResourceKey]))) > 0 AND LEN(LTRIM(RTRIM([ResourceKind]))) > 0");

        var entry = Entity<LocalizationEntry>(model, "WfLocalizationEntries");
        Key(entry, nameof(LocalizationEntry.ResourceKey), 256);
        entry.Property(x => x.Culture).HasMaxLength(5).UseCollation(KeyCollation).IsRequired();
        entry.Property(x => x.Value).IsRequired();
        Resource(entry, nameof(LocalizationEntry.ResourceKey));
        entry.HasIndex(x => new { x.TenantScopeId, x.ResourceKey, x.Culture }).IsUnique();
        entry.HasIndex(x => new { x.TenantScopeId, x.Culture, x.ResourceKey });
        Check(entry, "WfLocalizationEntries", "Culture", "[Culture] IN ('en','fr','pt')");

        var service = Entity<CatalogService>(model, "WfCatalogServices");
        Key(service, nameof(CatalogService.Code), 128);
        Key(service, nameof(CatalogService.TitleKey), 256);
        Key(service, nameof(CatalogService.ActivitiesKey), 256);
        service.Property(x => x.RowVersion).IsRowVersion();
        Resource(service, nameof(CatalogService.TitleKey)); Resource(service, nameof(CatalogService.ActivitiesKey));
        service.HasIndex(x => new { x.TenantScopeId, x.Code }).IsUnique();
        service.HasIndex(x => new { x.TenantScopeId, x.LegacyServiceId }).IsUnique().HasFilter("[LegacyServiceId] IS NOT NULL");
        service.HasIndex(x => new { x.TenantScopeId, x.OrganizationUnitId, x.IsActive, x.DisplayOrder, x.Code });
        Check(service, "WfCatalogServices", "Values", "LEN(LTRIM(RTRIM([Code]))) > 0 AND [DisplayOrder] > 0 AND [OrganizationUnitId] <> '00000000-0000-0000-0000-000000000000'");

        var outcome = Entity<ServiceOutcome>(model, "WfServiceOutcomes");
        Key(outcome, nameof(ServiceOutcome.LocalizationKey), 256); Resource(outcome, nameof(ServiceOutcome.LocalizationKey)); Reference<ServiceOutcome, CatalogService>(outcome, nameof(ServiceOutcome.ServiceId));
        outcome.HasIndex(x => new { x.TenantScopeId, x.ServiceId, x.SortOrder }).IsUnique();
        outcome.HasIndex(x => new { x.TenantScopeId, x.ServiceId, x.LocalizationKey }).IsUnique();
        Check(outcome, "WfServiceOutcomes", "SortOrder", "[SortOrder] > 0");

        var detail = Entity<ServiceDetail>(model, "WfServiceDetails");
        Key(detail, nameof(ServiceDetail.LocalizationKey), 256); Resource(detail, nameof(ServiceDetail.LocalizationKey)); Reference<ServiceDetail, CatalogService>(detail, nameof(ServiceDetail.ServiceId));
        detail.HasIndex(x => new { x.TenantScopeId, x.ServiceId, x.SortOrder }).IsUnique();
        detail.HasIndex(x => new { x.TenantScopeId, x.ServiceId, x.LocalizationKey }).IsUnique();
        Check(detail, "WfServiceDetails", "SortOrder", "[SortOrder] > 0");

        var document = Entity<SourceDocument>(model, "WfSourceDocuments");
        document.Property(x => x.DocumentName).HasMaxLength(255).IsRequired();
        document.Property(x => x.ContentHash).HasMaxLength(128); document.Property(x => x.DocumentVersion).HasMaxLength(128); document.Property(x => x.StorageReference).HasMaxLength(1024);
        Check(document, "WfSourceDocuments", "Name", "LEN(LTRIM(RTRIM([DocumentName]))) > 0");

        var source = Entity<SourceReference>(model, "WfSourceReferences");
        source.Property(x => x.Section).HasMaxLength(255); source.Property(x => x.Notes).HasMaxLength(2048);
        source.Property(x => x.ValidationStatus).HasConversion<short>();
        Reference<SourceReference, SourceDocument>(source, nameof(SourceReference.SourceDocumentId));
        source.HasIndex(x => new { x.TenantScopeId, x.SourceDocumentId, x.PageStart });
        Check(source, "WfSourceReferences", "Pages", "([PageStart] IS NULL OR [PageStart] >= 1) AND ([PageEnd] IS NULL OR ([PageStart] IS NOT NULL AND [PageEnd] >= [PageStart]))");
        Check(source, "WfSourceReferences", "Status", "[ValidationStatus] IN (0,1,2)");

        var serviceSource = Entity<ServiceSourceReference>(model, "WfServiceSourceReferences");
        Reference<ServiceSourceReference, CatalogService>(serviceSource, nameof(ServiceSourceReference.ServiceId)); Reference<ServiceSourceReference, SourceReference>(serviceSource, nameof(ServiceSourceReference.SourceReferenceId));
        serviceSource.HasIndex(x => new { x.TenantScopeId, x.ServiceId, x.SourceReferenceId }).IsUnique();
        var outcomeSource = Entity<OutcomeSourceReference>(model, "WfOutcomeSourceReferences");
        Reference<OutcomeSourceReference, ServiceOutcome>(outcomeSource, nameof(OutcomeSourceReference.OutcomeId)); Reference<OutcomeSourceReference, SourceReference>(outcomeSource, nameof(OutcomeSourceReference.SourceReferenceId));
        outcomeSource.HasIndex(x => new { x.TenantScopeId, x.OutcomeId, x.SourceReferenceId }).IsUnique();
        var detailSource = Entity<DetailSourceReference>(model, "WfDetailSourceReferences");
        Reference<DetailSourceReference, ServiceDetail>(detailSource, nameof(DetailSourceReference.DetailId)); Reference<DetailSourceReference, SourceReference>(detailSource, nameof(DetailSourceReference.SourceReferenceId));
        detailSource.HasIndex(x => new { x.TenantScopeId, x.DetailId, x.SourceReferenceId }).IsUnique();
    }
}