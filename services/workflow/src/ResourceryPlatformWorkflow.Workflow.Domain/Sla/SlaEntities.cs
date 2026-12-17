using System;
using ResourceryPlatformWorkflow.Workflow.Catalogue;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace ResourceryPlatformWorkflow.Workflow.Sla;

// Persistence only. Publishing, activation, locking and execution are not implemented.
public class SlaPolicy : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public string Code { get; private set; }
    public string DescriptionKey { get; private set; }
    public bool IsActive { get; private set; }
    public byte[] RowVersion { get; private set; }
    protected SlaPolicy() { }
    public SlaPolicy(Guid id, ICurrentTenant tenant, string code, string descriptionKey) : base(CatalogueScope.Id(id))
    { (TenantId, TenantScopeId) = CatalogueScope.From(tenant); Code = CatalogueScope.Key(code, 128); DescriptionKey = CatalogueScope.Key(descriptionKey, 256); }
}

public class SlaPolicyVersion : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public Guid PolicyId { get; private set; }
    public int Version { get; private set; }
    public SlaVersionStatus Status { get; private set; }
    public Guid? CalendarVersionId { get; private set; }
    public DateTime? PublishedAt { get; private set; }
    public Guid? PublishedByUserId { get; private set; }
    public byte[] RowVersion { get; private set; }
    protected SlaPolicyVersion() { }
    public SlaPolicyVersion(Guid id, ICurrentTenant tenant, Guid policyId, int version, Guid? calendarVersionId = null) : base(CatalogueScope.Id(id))
    {
        (TenantId, TenantScopeId) = CatalogueScope.From(tenant); PolicyId = CatalogueScope.Id(policyId);
        Version = version > 0 ? version : throw new ArgumentOutOfRangeException(nameof(version));
        if (calendarVersionId == Guid.Empty) throw new ArgumentException("Invalid calendar version ID.", nameof(calendarVersionId));
        CalendarVersionId = calendarVersionId; Status = SlaVersionStatus.Draft;
    }
}

public class SlaRule : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public Guid PolicyVersionId { get; private set; }
    public string Code { get; private set; }
    public string DescriptionKey { get; private set; }
    public int Priority { get; private set; }
    public bool IsDefault { get; private set; }
    public SlaRuleScope Scope { get; private set; }
    public string AnchorEventCode { get; private set; }
    public SlaDirection Direction { get; private set; }
    public decimal? Duration { get; private set; }
    public SlaDurationUnit? DurationUnit { get; private set; }
    public bool AllowPause { get; private set; }
    public bool IsManual { get; private set; }
    protected SlaRule() { }
    public SlaRule(Guid id, ICurrentTenant tenant, Guid policyVersionId, string code, string descriptionKey, int priority,
        bool isDefault, SlaRuleScope scope, string anchorEventCode, SlaDirection direction, bool allowPause, bool isManual,
        decimal? duration = null, SlaDurationUnit? durationUnit = null) : base(CatalogueScope.Id(id))
    {
        (TenantId, TenantScopeId) = CatalogueScope.From(tenant); PolicyVersionId = CatalogueScope.Id(policyVersionId);
        Code = CatalogueScope.Key(code, 128); DescriptionKey = CatalogueScope.Key(descriptionKey, 256);
        Priority = priority; IsDefault = isDefault; Scope = scope; AnchorEventCode = CatalogueScope.Key(anchorEventCode, 128);
        Direction = direction; AllowPause = allowPause; IsManual = isManual; Duration = duration; DurationUnit = durationUnit;
    }
}

public class SlaCalendar : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public string Code { get; private set; }
    public string NameKey { get; private set; }
    protected SlaCalendar() { }
    public SlaCalendar(Guid id, ICurrentTenant tenant, string code, string nameKey) : base(CatalogueScope.Id(id))
    { (TenantId, TenantScopeId) = CatalogueScope.From(tenant); Code = CatalogueScope.Key(code, 128); NameKey = CatalogueScope.Key(nameKey, 256); }
}

public class SlaCalendarVersion : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public Guid CalendarId { get; private set; }
    public int Version { get; private set; }
    public SlaVersionStatus Status { get; private set; }
    public string TimeZoneId { get; private set; }
    public DateTime? PublishedAt { get; private set; }
    public byte[] RowVersion { get; private set; }
    protected SlaCalendarVersion() { }
    public SlaCalendarVersion(Guid id, ICurrentTenant tenant, Guid calendarId, int version, string timeZoneId) : base(CatalogueScope.Id(id))
    {
        (TenantId, TenantScopeId) = CatalogueScope.From(tenant); CalendarId = CatalogueScope.Id(calendarId);
        Version = version > 0 ? version : throw new ArgumentOutOfRangeException(nameof(version));
        TimeZoneId = CatalogueScope.Text(timeZoneId, 128); Status = SlaVersionStatus.Draft;
    }
}

public class SlaCalendarWindow : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public Guid CalendarVersionId { get; private set; }
    public DayOfWeek DayOfWeek { get; private set; }
    public TimeOnly StartLocal { get; private set; }
    public TimeOnly EndLocal { get; private set; }
    protected SlaCalendarWindow() { }
    public SlaCalendarWindow(Guid id, ICurrentTenant tenant, Guid calendarVersionId, DayOfWeek dayOfWeek, TimeOnly startLocal, TimeOnly endLocal) : base(CatalogueScope.Id(id))
    { (TenantId, TenantScopeId) = CatalogueScope.From(tenant); CalendarVersionId = CatalogueScope.Id(calendarVersionId); DayOfWeek = dayOfWeek; StartLocal = startLocal; EndLocal = endLocal; }
}

public class SlaCalendarException : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TenantScopeId { get; private set; }
    public Guid CalendarVersionId { get; private set; }
    public DateOnly LocalDate { get; private set; }
    public bool IsClosed { get; private set; }
    public TimeOnly? StartLocal { get; private set; }
    public TimeOnly? EndLocal { get; private set; }
    public string DescriptionKey { get; private set; }
    protected SlaCalendarException() { }
    public SlaCalendarException(Guid id, ICurrentTenant tenant, Guid calendarVersionId, DateOnly localDate, bool isClosed, TimeOnly? startLocal = null, TimeOnly? endLocal = null, string descriptionKey = null) : base(CatalogueScope.Id(id))
    {
        (TenantId, TenantScopeId) = CatalogueScope.From(tenant); CalendarVersionId = CatalogueScope.Id(calendarVersionId);
        LocalDate = localDate; IsClosed = isClosed; StartLocal = startLocal; EndLocal = endLocal;
        DescriptionKey = descriptionKey == null ? null : CatalogueScope.Key(descriptionKey, 256);
    }
}