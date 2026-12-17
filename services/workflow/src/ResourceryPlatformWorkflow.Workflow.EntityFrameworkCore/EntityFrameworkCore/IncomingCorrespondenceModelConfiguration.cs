using Microsoft.EntityFrameworkCore;
using ResourceryPlatformWorkflow.Workflow.IncomingCorrespondences;
using ResourceryPlatformWorkflow.Workflow.Requests;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace ResourceryPlatformWorkflow.Workflow.EntityFrameworkCore;

internal static class IncomingCorrespondenceModelConfiguration
{
    private const string Scope = "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')";

    public static void ConfigureIncomingCorrespondence(this ModelBuilder model)
    {
        var record = model.Entity<IncomingCorrespondenceRecord>();
        record.ToTable(WorkflowDbProperties.DbTablePrefix + "IncomingCorrespondenceRecords", WorkflowDbProperties.DbSchema,
            t => t.HasCheckConstraint("CK_IncomingCorrespondenceRecords_Scope", Scope));
        record.ConfigureByConvention();
        record.ConfigureMultiTenant();
        record.HasAlternateKey(x => new { x.TenantScopeId, x.Id });
        record.HasOne<Request>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.Restrict);
        // Unfiltered: soft deletion does not free the request for a second record.
        record.HasIndex(x => x.RequestId).IsUnique();
        record.HasIndex(x => x.TenantId);

        var minute = model.Entity<CorrespondenceMinuteEntry>();
        minute.ToTable(WorkflowDbProperties.DbTablePrefix + "CorrespondenceMinuteEntries", WorkflowDbProperties.DbSchema, t =>
        {
            t.HasCheckConstraint("CK_CorrespondenceMinuteEntries_Scope", Scope);
            t.HasCheckConstraint("CK_CorrespondenceMinuteEntries_Text", "LEN(LTRIM(RTRIM([Text]))) > 0 AND LEN([Text]) <= 4096");
        });
        minute.ConfigureByConvention();
        minute.ConfigureMultiTenant();
        minute.Property(x => x.Text).IsRequired().HasMaxLength(CorrespondenceMinuteEntry.MaxTextLength);
        minute.HasOne<IncomingCorrespondenceRecord>().WithMany()
            .HasForeignKey(x => new { x.TenantScopeId, x.CorrespondenceId })
            .HasPrincipalKey(x => new { x.TenantScopeId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        minute.HasIndex(x => x.TenantId);

        var task = model.Entity<CorrespondenceSubmissionReviewTask>();
        task.ToTable(WorkflowDbProperties.DbTablePrefix + "CorrespondenceSubmissionReviewTasks", WorkflowDbProperties.DbSchema, t =>
        {
            t.HasCheckConstraint("CK_CorrespondenceSubmissionReviewTasks_Scope", "[TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000'");
            t.HasCheckConstraint("CK_CorrespondenceSubmissionReviewTasks_Revision", "[Revision] >= 0");
        });
        task.ConfigureByConvention();
        task.ConfigureMultiTenant();
        task.Property(x => x.Revision).IsConcurrencyToken();
        task.HasOne<IncomingCorrespondenceRecord>().WithMany()
            .HasForeignKey(x => new { x.TenantScopeId, x.CorrespondenceId })
            .HasPrincipalKey(x => new { x.TenantScopeId, x.Id }).OnDelete(DeleteBehavior.Restrict);
        task.HasIndex(x => new { x.TenantScopeId, x.CorrespondenceId }).IsUnique();
        task.HasIndex(x => x.TenantId);
    }
}