using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ResourceryPlatformWorkflow.Workflow.Catalogue;
using ResourceryPlatformWorkflow.Workflow.Sla;
using ResourceryPlatformWorkflow.Workflow.WorkflowDefinitions;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.EntityFrameworkCore.Modeling;
using Volo.Abp.MultiTenancy;

namespace ResourceryPlatformWorkflow.Workflow.EntityFrameworkCore;

internal static class SlaModelConfiguration
{
    private const string Collation = "Latin1_General_100_BIN2";
    private const string Scope = "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')";

    private static EntityTypeBuilder<T> Entity<T>(ModelBuilder model, string table) where T : FullAuditedAggregateRoot<Guid>, IMultiTenant
    {
        var b = model.Entity<T>();
        b.ToTable(WorkflowDbProperties.DbTablePrefix + table, WorkflowDbProperties.DbSchema, t => t.HasCheckConstraint("CK_" + table + "_Scope", Scope));
        b.ConfigureByConvention(); b.ConfigureMultiTenant(); b.HasKey("Id"); b.HasAlternateKey("TenantScopeId", "Id");
        return b;
    }
    private static void Check<T>(EntityTypeBuilder<T> b, string table, string name, string sql) where T : class =>
        b.ToTable(WorkflowDbProperties.DbTablePrefix + table, WorkflowDbProperties.DbSchema, t => t.HasCheckConstraint("CK_" + table + "_" + name, sql));
    private static void Key<T>(EntityTypeBuilder<T> b, string name, int length, bool required = true) where T : class =>
        b.Property<string>(name).HasMaxLength(length).UseCollation(Collation).IsRequired(required);
    private static void Ref<T, TPrincipal>(EntityTypeBuilder<T> b, string property) where T : class where TPrincipal : class =>
        b.HasOne<TPrincipal>().WithMany().HasForeignKey("TenantScopeId", property).HasPrincipalKey("TenantScopeId", "Id").OnDelete(DeleteBehavior.Restrict);
    private static void Resource<T>(EntityTypeBuilder<T> b, string property) where T : class =>
        b.HasOne<LocalizationResource>().WithMany().HasForeignKey("TenantScopeId", property).HasPrincipalKey("TenantScopeId", "ResourceKey").OnDelete(DeleteBehavior.Restrict);

    public static void ConfigureSla(this ModelBuilder model)
    {
        var policy = Entity<SlaPolicy>(model, "WfSlaPolicies");
        Key(policy, nameof(SlaPolicy.Code), 128); Key(policy, nameof(SlaPolicy.DescriptionKey), 256);
        policy.Property(x => x.RowVersion).IsRowVersion().IsRequired(); Resource(policy, nameof(SlaPolicy.DescriptionKey));
        policy.HasIndex(x => new { x.TenantScopeId, x.Code }).IsUnique();
        Check(policy, "WfSlaPolicies", "Code", "LEN(LTRIM(RTRIM([Code]))) > 0");

        var calendar = Entity<SlaCalendar>(model, "WfSlaCalendars");
        Key(calendar, nameof(SlaCalendar.Code), 128); Key(calendar, nameof(SlaCalendar.NameKey), 256); Resource(calendar, nameof(SlaCalendar.NameKey));
        calendar.HasIndex(x => new { x.TenantScopeId, x.Code }).IsUnique();
        Check(calendar, "WfSlaCalendars", "Code", "LEN(LTRIM(RTRIM([Code]))) > 0");

        var calendarVersion = Entity<SlaCalendarVersion>(model, "WfSlaCalendarVersions");
        calendarVersion.Property(x => x.Status).HasConversion<short>(); calendarVersion.Property(x => x.RowVersion).IsRowVersion().IsRequired();
        calendarVersion.Property(x => x.TimeZoneId).HasMaxLength(128).IsRequired(); calendarVersion.Property(x => x.PublishedAt).HasColumnType("datetime2(7)");
        Ref<SlaCalendarVersion, SlaCalendar>(calendarVersion, nameof(SlaCalendarVersion.CalendarId));
        calendarVersion.HasIndex(x => new { x.TenantScopeId, x.CalendarId, x.Version }).IsUnique();
        Check(calendarVersion, "WfSlaCalendarVersions", "Values", "[Version] > 0 AND [Status] IN (0,1) AND LEN(LTRIM(RTRIM([TimeZoneId]))) > 0");

        var version = Entity<SlaPolicyVersion>(model, "WfSlaPolicyVersions");
        version.Property(x => x.Status).HasConversion<short>(); version.Property(x => x.RowVersion).IsRowVersion().IsRequired(); version.Property(x => x.PublishedAt).HasColumnType("datetime2(7)");
        Ref<SlaPolicyVersion, SlaPolicy>(version, nameof(SlaPolicyVersion.PolicyId)); Ref<SlaPolicyVersion, SlaCalendarVersion>(version, nameof(SlaPolicyVersion.CalendarVersionId));
        version.HasIndex(x => new { x.TenantScopeId, x.PolicyId, x.Version }).IsUnique();
        Check(version, "WfSlaPolicyVersions", "Values", "[Version] > 0 AND [Status] IN (0,1)");

        var rule = Entity<SlaRule>(model, "WfSlaRules");
        Key(rule, nameof(SlaRule.Code), 128); Key(rule, nameof(SlaRule.DescriptionKey), 256); Key(rule, nameof(SlaRule.AnchorEventCode), 128);
        rule.Property(x => x.Scope).HasConversion<short>(); rule.Property(x => x.Direction).HasConversion<short>(); rule.Property(x => x.DurationUnit).HasConversion<short>(); rule.Property(x => x.Duration).HasPrecision(19, 4);
        Ref<SlaRule, SlaPolicyVersion>(rule, nameof(SlaRule.PolicyVersionId)); Resource(rule, nameof(SlaRule.DescriptionKey));
        rule.HasAlternateKey(x => new { x.TenantScopeId, x.PolicyVersionId, x.Id });
        rule.HasIndex(x => new { x.TenantScopeId, x.PolicyVersionId, x.Code }).IsUnique();
        rule.HasIndex(x => new { x.TenantScopeId, x.PolicyVersionId, x.Priority }).IsUnique();
        rule.HasIndex(x => new { x.TenantScopeId, x.PolicyVersionId }).IsUnique().HasFilter("[IsDefault] = 1 AND [IsDeleted] = 0").HasDatabaseName("UX_WfSlaRules_Default");
        Check(rule, "WfSlaRules", "Values", "LEN(LTRIM(RTRIM([Code]))) > 0 AND LEN(LTRIM(RTRIM([AnchorEventCode]))) > 0 AND [Scope] IN (0,1) AND [Direction] IN (0,1) AND ([DurationUnit] IS NULL OR [DurationUnit] IN (0,1,2,3)) AND (([IsManual] = 1 AND [Duration] IS NULL AND [DurationUnit] IS NULL) OR ([IsManual] = 0 AND [Duration] IS NOT NULL AND [Duration] >= 0 AND [DurationUnit] IS NOT NULL))");

        var window = Entity<SlaCalendarWindow>(model, "WfSlaCalendarWindows");
        window.Property(x => x.DayOfWeek).HasConversion<short>(); window.Property(x => x.StartLocal).HasColumnType("time(7)"); window.Property(x => x.EndLocal).HasColumnType("time(7)");
        Ref<SlaCalendarWindow, SlaCalendarVersion>(window, nameof(SlaCalendarWindow.CalendarVersionId));
        window.HasIndex(x => new { x.TenantScopeId, x.CalendarVersionId, x.DayOfWeek, x.StartLocal }).IsUnique();
        Check(window, "WfSlaCalendarWindows", "Values", "[DayOfWeek] IN (0,1,2,3,4,5,6) AND [StartLocal] < [EndLocal]");

        var exception = Entity<SlaCalendarException>(model, "WfSlaCalendarExceptions");
        exception.Property(x => x.LocalDate).HasColumnType("date"); exception.Property(x => x.StartLocal).HasColumnType("time(7)"); exception.Property(x => x.EndLocal).HasColumnType("time(7)");
        Key(exception, nameof(SlaCalendarException.DescriptionKey), 256, false); Resource(exception, nameof(SlaCalendarException.DescriptionKey));
        Ref<SlaCalendarException, SlaCalendarVersion>(exception, nameof(SlaCalendarException.CalendarVersionId));
        exception.HasIndex(x => new { x.TenantScopeId, x.CalendarVersionId, x.LocalDate, x.StartLocal }).IsUnique().HasFilter(null);
        Check(exception, "WfSlaCalendarExceptions", "Values", "([IsClosed] = 1 AND [StartLocal] IS NULL AND [EndLocal] IS NULL) OR ([IsClosed] = 0 AND [StartLocal] IS NOT NULL AND [EndLocal] IS NOT NULL AND [StartLocal] < [EndLocal])");

        Ref<CatalogService, SlaPolicy>(model.Entity<CatalogService>(), nameof(CatalogService.SlaPolicyId));
        Ref<WorkflowStep, SlaPolicy>(model.Entity<WorkflowStep>(), nameof(WorkflowStep.SlaPolicyId));
    }
}