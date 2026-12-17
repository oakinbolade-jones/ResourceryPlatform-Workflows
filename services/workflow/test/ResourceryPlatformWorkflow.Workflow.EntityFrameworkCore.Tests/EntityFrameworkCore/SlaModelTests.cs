using System;
using System.Linq;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using NSubstitute;
using ResourceryPlatformWorkflow.Workflow.Catalogue;
using ResourceryPlatformWorkflow.Workflow.Migrations;
using ResourceryPlatformWorkflow.Workflow.Sla;
using ResourceryPlatformWorkflow.Workflow.WorkflowDefinitions;
using Shouldly;
using Volo.Abp.MultiTenancy;
using Xunit;

namespace ResourceryPlatformWorkflow.Workflow.EntityFrameworkCore;

public class SlaModelTests
{
    [Fact]
    public void Constructors_use_ambient_scope_and_create_only_drafts()
    {
        var tenant = Substitute.For<ICurrentTenant>();
        var tenantId = Guid.NewGuid(); tenant.Id.Returns(tenantId);
        var policy = new SlaPolicy(Guid.NewGuid(), tenant, " Policy ", " Description ");
        var version = new SlaPolicyVersion(Guid.NewGuid(), tenant, policy.Id, 1);
        var calendarVersion = new SlaCalendarVersion(Guid.NewGuid(), tenant, Guid.NewGuid(), 1, "Europe/Paris");
        policy.TenantScopeId.ShouldBe(tenantId); policy.Code.ShouldBe("policy"); policy.IsActive.ShouldBeFalse();
        version.Status.ShouldBe(SlaVersionStatus.Draft); calendarVersion.Status.ShouldBe(SlaVersionStatus.Draft);
        tenant.Id.Returns((Guid?)null);
        new SlaCalendar(Guid.NewGuid(), tenant, "calendar", "name").TenantScopeId.ShouldBe(Guid.Empty);
        tenant.Id.Returns(Guid.Empty);
        Should.Throw<ArgumentException>(() => new SlaPolicy(Guid.NewGuid(), tenant, "x", "y"));
    }

    [Fact]
    public void Sql_server_model_is_scoped_and_migration_is_additive()
    {
        using var context = new WorkflowDbContext(new DbContextOptionsBuilder<WorkflowDbContext>().UseSqlServer("Server=localhost;Database=ModelOnly;Trusted_Connection=True;TrustServerCertificate=True").Options);
        var model = context.GetService<IDesignTimeModel>().Model;
        var entities = model.GetEntityTypes().Where(e => e.ClrType.Namespace == typeof(SlaPolicy).Namespace).ToArray();
        entities.Length.ShouldBe(7);
        foreach (var entity in entities)
        {
            entity.GetCheckConstraints().Any(c => c.Name.EndsWith("_Scope")).ShouldBeTrue();
            foreach (var fk in entity.GetForeignKeys())
            {
                fk.Properties.First().Name.ShouldBe("TenantScopeId");
                fk.PrincipalKey.Properties.First().Name.ShouldBe("TenantScopeId");
                fk.DeleteBehavior.ShouldBe(DeleteBehavior.Restrict);
            }
        }
        foreach (var type in new[] { typeof(SlaPolicy), typeof(SlaPolicyVersion), typeof(SlaCalendarVersion) })
            model.FindEntityType(type).FindProperty("RowVersion").IsConcurrencyToken.ShouldBeTrue();
        foreach (var type in new[] { typeof(CatalogService), typeof(WorkflowStep) })
        {
            var fk = model.FindEntityType(type).GetForeignKeys().Single(f => f.PrincipalEntityType.ClrType == typeof(SlaPolicy));
            fk.Properties.Select(p => p.Name).ShouldBe(new[] { "TenantScopeId", "SlaPolicyId" });
            fk.DeleteBehavior.ShouldBe(DeleteBehavior.Restrict);
        }
        var sql = context.Database.GenerateCreateScript();
        sql.ShouldContain("FOREIGN KEY ([TenantScopeId], [DefinitionId], [ConditionSetId])");
        sql.ShouldContain("CK_WfSlaCalendarExceptions_Values");
        sql.ShouldContain("[IsDefault] = 1 AND [IsDeleted] = 0");
        sql.ShouldContain("[StartLocal] < [EndLocal]");
        var operations = new AddSlaPolicyCalendarPersistence().UpOperations;
        operations.OfType<CreateTableOperation>().Count().ShouldBe(7);
        operations.OfType<AddColumnOperation>().Count().ShouldBe(2);
        operations.ShouldNotContain(op => op is DropTableOperation || op is DropColumnOperation || op is DropForeignKeyOperation || op is DropIndexOperation || op is AlterColumnOperation);
        Should.Throw<NotSupportedException>(() => new AddSlaPolicyCalendarPersistence().DownOperations);
    }

    [Fact]
    public void Relational_constraints_reject_cross_tenant_links_and_invalid_sla_rows()
    {
        using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True"); connection.Open();
        connection.CreateCollation("Latin1_General_100_BIN2", string.CompareOrdinal);
        connection.CreateFunction<string, int>("LEN", value => value?.TrimEnd().Length ?? 0);
        using var context = new WorkflowDbContext(new DbContextOptionsBuilder<WorkflowDbContext>().UseSqlite(connection).Options);
        context.Database.EnsureCreated();
        var tenant = Guid.NewGuid(); var other = Guid.NewGuid(); var policy = Guid.NewGuid(); var otherPolicy = Guid.NewGuid(); var calendar = Guid.NewGuid();
        var calendarVersion = Guid.NewGuid(); var version = Guid.NewGuid(); var service = Guid.NewGuid(); var definition = Guid.NewGuid(); var step = Guid.NewGuid();
        void Execute(string sql, params (string, object)[] args)
        {
            using var command = connection.CreateCommand(); command.CommandText = sql;
            foreach (var (name, value) in args) command.Parameters.AddWithValue(name, value);
            command.ExecuteNonQuery();
        }
        const string ac = "ExtraProperties,ConcurrencyStamp,CreationTime,IsDeleted";
        const string av = "'{}','stamp','2026-01-01',0";
        Execute($"INSERT INTO WfLocalizationResources (Id,TenantId,TenantScopeId,ResourceKey,ResourceKind,IsLocked,{ac}) VALUES ($id,$t,$t,'key','title',0,{av})", ("$id", Guid.NewGuid()), ("$t", tenant));
        Execute($"INSERT INTO WfLocalizationResources (Id,TenantId,TenantScopeId,ResourceKey,ResourceKind,IsLocked,{ac}) VALUES ($id,$t,$t,'key','title',0,{av})", ("$id", Guid.NewGuid()), ("$t", other));
        Execute($"INSERT INTO WfSlaPolicies (Id,TenantId,TenantScopeId,Code,DescriptionKey,IsActive,RowVersion,{ac}) VALUES ($id,$t,$t,'policy','key',0,$rv,{av})", ("$id", policy), ("$t", tenant), ("$rv", new byte[8]));
        Execute($"INSERT INTO WfSlaPolicies (Id,TenantId,TenantScopeId,Code,DescriptionKey,IsActive,RowVersion,{ac}) VALUES ($id,$t,$t,'policy','key',0,$rv,{av})", ("$id", otherPolicy), ("$t", other), ("$rv", new byte[8]));
        Execute($"INSERT INTO WfSlaCalendars (Id,TenantId,TenantScopeId,Code,NameKey,{ac}) VALUES ($id,$t,$t,'calendar','key',{av})", ("$id", calendar), ("$t", tenant));
        Execute($"INSERT INTO WfSlaCalendarVersions (Id,TenantId,TenantScopeId,CalendarId,Version,Status,TimeZoneId,RowVersion,{ac}) VALUES ($id,$t,$t,$cal,1,0,'Europe/Paris',$rv,{av})", ("$id", calendarVersion), ("$t", tenant), ("$cal", calendar), ("$rv", new byte[8]));
        Execute($"INSERT INTO WfSlaPolicyVersions (Id,TenantId,TenantScopeId,PolicyId,Version,Status,CalendarVersionId,RowVersion,{ac}) VALUES ($id,$t,$t,$p,1,0,$cal,$rv,{av})", ("$id", version), ("$t", tenant), ("$p", policy), ("$cal", calendarVersion), ("$rv", new byte[8]));
        Should.Throw<SqliteException>(() => Execute($"INSERT INTO WfSlaPolicyVersions (Id,TenantId,TenantScopeId,PolicyId,Version,Status,CalendarVersionId,RowVersion,{ac}) VALUES ($id,$t,$t,$p,1,0,$cal,$rv,{av})", ("$id", Guid.NewGuid()), ("$t", other), ("$p", policy), ("$cal", calendarVersion), ("$rv", new byte[8])));
        Execute($"INSERT INTO WfCatalogServices (Id,TenantId,TenantScopeId,Code,TitleKey,ActivitiesKey,OrganizationUnitId,IsActive,DisplayOrder,RowVersion,SlaPolicyId,{ac}) VALUES ($id,$t,$t,'service','key','key',$ou,0,1,$rv,$p,{av})", ("$id", service), ("$t", tenant), ("$ou", Guid.NewGuid()), ("$rv", new byte[8]), ("$p", policy));
        Execute($"INSERT INTO WfDefinitions (Id,TenantId,TenantScopeId,ServiceId,Code,NameKey,Version,Status,IsActive,RowVersion,{ac}) VALUES ($id,$t,$t,$s,'def','key',1,0,0,$rv,{av})", ("$id", definition), ("$t", tenant), ("$s", service), ("$rv", new byte[8]));
        Execute($"INSERT INTO WfSteps (Id,TenantId,TenantScopeId,DefinitionId,Code,TitleKey,StepType,Sequence,IsMandatory,AllowReassignment,IsActive,SlaPolicyId,{ac}) VALUES ($id,$t,$t,$d,'step','key',1,1,1,0,0,$p,{av})", ("$id", step), ("$t", tenant), ("$d", definition), ("$p", policy));
        Should.Throw<SqliteException>(() => Execute("UPDATE WfSteps SET SlaPolicyId = $p WHERE Id = $id", ("$p", Guid.NewGuid()), ("$id", step)));
        Should.Throw<SqliteException>(() => Execute("UPDATE WfSteps SET SlaPolicyId = $p WHERE Id = $id", ("$p", otherPolicy), ("$id", step)));
        Should.Throw<SqliteException>(() => Execute("UPDATE WfCatalogServices SET SlaPolicyId = $p WHERE Id = $id", ("$p", otherPolicy), ("$id", service)));
        Should.Throw<SqliteException>(() => Execute("DELETE FROM WfSlaPolicies WHERE Id = $id", ("$id", policy)));
        void Window(int day, string start, string end) => Execute($"INSERT INTO WfSlaCalendarWindows (Id,TenantId,TenantScopeId,CalendarVersionId,DayOfWeek,StartLocal,EndLocal,{ac}) VALUES ($id,$t,$t,$c,$day,$start,$end,{av})", ("$id", Guid.NewGuid()), ("$t", tenant), ("$c", calendarVersion), ("$day", day), ("$start", start), ("$end", end));
        Window(1, "09:00", "17:00");
        Should.Throw<SqliteException>(() => Window(1, "09:00", "18:00"));
        Should.Throw<SqliteException>(() => Window(7, "09:00", "17:00"));
        Should.Throw<SqliteException>(() => Window(2, "17:00", "09:00"));
        void Exception(bool closed, object start, object end) => Execute($"INSERT INTO WfSlaCalendarExceptions (Id,TenantId,TenantScopeId,CalendarVersionId,LocalDate,IsClosed,StartLocal,EndLocal,{ac}) VALUES ($id,$t,$t,$c,'2026-01-01',$closed,$start,$end,{av})", ("$id", Guid.NewGuid()), ("$t", tenant), ("$c", calendarVersion), ("$closed", closed), ("$start", start), ("$end", end));
        Exception(true, DBNull.Value, DBNull.Value);
        Should.Throw<SqliteException>(() => Exception(true, "09:00", "17:00"));
        Should.Throw<SqliteException>(() => Exception(false, "09:00", DBNull.Value));
        void Rule(string code, int priority, bool isDefault, bool manual, object duration, object unit) => Execute($"INSERT INTO WfSlaRules (Id,TenantId,TenantScopeId,PolicyVersionId,Code,DescriptionKey,Priority,IsDefault,Scope,AnchorEventCode,Direction,Duration,DurationUnit,AllowPause,IsManual,{ac}) VALUES ($id,$t,$t,$v,$code,'key',$priority,$default,0,'anchor',1,$duration,$unit,0,$manual,{av})", ("$id", Guid.NewGuid()), ("$t", tenant), ("$v", version), ("$code", code), ("$priority", priority), ("$default", isDefault), ("$duration", duration), ("$unit", unit), ("$manual", manual));
        Rule("first", 1, true, false, 4, 2);
        Should.Throw<SqliteException>(() => Rule("second", 2, true, false, 1, 2));
        Should.Throw<SqliteException>(() => Rule("third", 3, false, true, 1, 2));
        Should.Throw<SqliteException>(() => Rule("fourth", 4, false, false, 1, DBNull.Value));
        Should.Throw<SqliteException>(() => Rule("empty", 6, false, false, DBNull.Value, DBNull.Value));
        Rule("manual", 5, false, true, DBNull.Value, DBNull.Value);
    }
}