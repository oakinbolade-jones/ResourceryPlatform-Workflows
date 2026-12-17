using Microsoft.EntityFrameworkCore;
using ResourceryPlatformWorkflow.Workflow.CatalogueImportStaging;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace ResourceryPlatformWorkflow.Workflow.EntityFrameworkCore;

internal static class CatalogueImportStagingModelConfiguration
{
    private const string ScopeCheck = "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')";

    public static void ConfigureCatalogueImportStaging(this ModelBuilder builder)
    {
        var batch = builder.Entity<CatalogueImportBatch>();
        batch.ToTable(WorkflowDbProperties.DbTablePrefix + "CatalogueImportBatches", WorkflowDbProperties.DbSchema,
            t => t.HasCheckConstraint("CK_CatalogueImportBatches_Scope", ScopeCheck));
        batch.ConfigureByConvention();
        batch.ConfigureMultiTenant();
        batch.HasAlternateKey(x => new { x.TenantScopeId, x.Id });
        batch.Property(x => x.FileHash).HasMaxLength(64).IsRequired();
        batch.Property(x => x.WorkbookContent).IsRequired();
        batch.Property(x => x.IssuesJson).IsRequired();
        batch.Property(x => x.SchemaVersion).HasDefaultValue(1);
        batch.HasIndex(x => new { x.TenantScopeId, x.FileHash, x.SchemaVersion }).IsUnique();

        var row = builder.Entity<CatalogueImportRow>();
        row.ToTable(WorkflowDbProperties.DbTablePrefix + "CatalogueImportRows", WorkflowDbProperties.DbSchema,
            t => t.HasCheckConstraint("CK_CatalogueImportRows_Scope", ScopeCheck));
        row.ConfigureByConvention();
        row.ConfigureMultiTenant();
        row.Property(x => x.Sheet).HasMaxLength(255).IsRequired();
        row.Property(x => x.PayloadJson).IsRequired();
        row.Property(x => x.IssuesJson).IsRequired();
        row.HasIndex(x => new { x.TenantScopeId, x.BatchId, x.Ordinal }).IsUnique();
        row.HasOne<CatalogueImportBatch>().WithMany().HasForeignKey(x => new { x.TenantScopeId, x.BatchId })
            .HasPrincipalKey(x => new { x.TenantScopeId, x.Id }).OnDelete(DeleteBehavior.Cascade);
    }
}