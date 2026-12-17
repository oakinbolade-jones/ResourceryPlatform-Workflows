using System;
using System.Linq;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using NSubstitute;
using ResourceryPlatformWorkflow.Workflow.IncomingCorrespondences;
using ResourceryPlatformWorkflow.Workflow.Requests;
using Shouldly;
using Volo.Abp.MultiTenancy;
using Xunit;

namespace ResourceryPlatformWorkflow.Workflow.EntityFrameworkCore;

public class IncomingCorrespondenceModelTests
{
    [Fact]
    public void Constructors_validate_scope_type_ids_and_minute_text()
    {
        var tenantId = Guid.NewGuid();
        var tenant = Substitute.For<ICurrentTenant>();
        tenant.Id.Returns(tenantId);
        var request = new Request(Guid.NewGuid(), null, null, Guid.NewGuid(), RequestType.IncommingCorrespondence, null, "Subject");
        // ABP normally assigns Request.TenantId on insertion.
        typeof(Request).GetProperty(nameof(Request.TenantId)).SetValue(request, tenantId);
        var record = new IncomingCorrespondenceRecord(Guid.NewGuid(), tenant, request);
        record.TenantId.ShouldBe(tenantId);
        record.RequestId.ShouldBe(request.Id);
        var minute = new CorrespondenceMinuteEntry(Guid.NewGuid(), tenant, record, "  Please review  ");
        minute.Text.ShouldBe("Please review");
        minute.TenantScopeId.ShouldBe(tenantId);
        Should.Throw<ArgumentException>(() => new CorrespondenceMinuteEntry(Guid.NewGuid(), tenant, record, "  "));
        Should.Throw<ArgumentException>(() => new CorrespondenceMinuteEntry(Guid.NewGuid(), tenant, record, new string('x', 4097)));
        Should.Throw<ArgumentException>(() => new IncomingCorrespondenceRecord(Guid.Empty, tenant, request));
        tenant.Id.Returns(Guid.NewGuid());
        Should.Throw<ArgumentException>(() => new IncomingCorrespondenceRecord(Guid.NewGuid(), tenant, request));
        Should.Throw<ArgumentException>(() => new CorrespondenceMinuteEntry(Guid.NewGuid(), tenant, record, "text"));
        tenant.Id.Returns(tenantId);
        request.SetRequestType(RequestType.Meeting);
        Should.Throw<ArgumentException>(() => new IncomingCorrespondenceRecord(Guid.NewGuid(), tenant, request));
        tenant.Id.Returns(Guid.Empty);
        Should.Throw<ArgumentException>(() => new IncomingCorrespondenceRecord(Guid.NewGuid(), tenant, request));

        var host = Substitute.For<ICurrentTenant>();
        var hostRequest = new Request(Guid.NewGuid(), null, null, Guid.NewGuid(), RequestType.IncommingCorrespondence, null, "Subject");
        var hostRecord = new IncomingCorrespondenceRecord(Guid.NewGuid(), host, hostRequest);
        hostRecord.TenantId.ShouldBeNull();
        hostRecord.TenantScopeId.ShouldBe(Guid.Empty);
        new CorrespondenceMinuteEntry(Guid.NewGuid(), host, hostRecord, "host note").TenantScopeId.ShouldBe(Guid.Empty);
        hostRequest.IsDeleted = true;
        Should.Throw<ArgumentException>(() => new IncomingCorrespondenceRecord(Guid.NewGuid(), host, hostRequest));
        hostRecord.IsDeleted = true;
        Should.Throw<ArgumentException>(() => new CorrespondenceMinuteEntry(Guid.NewGuid(), host, hostRecord, "text"));
    }

    [Fact]
    public void Sql_server_migration_is_additive_and_matches_the_current_model()
    {
        using var context = new WorkflowDbContext(new DbContextOptionsBuilder<WorkflowDbContext>()
            .UseSqlServer("Server=localhost;Database=ModelOnly;Trusted_Connection=True;TrustServerCertificate=True").Options);
        var assembly = context.GetService<IMigrationsAssembly>();
        var migration = assembly.Migrations.Single(x => x.Key.EndsWith("_AddIncomingCorrespondenceFoundation"));
        var operations = assembly.CreateMigration(migration.Value, "Microsoft.EntityFrameworkCore.SqlServer").UpOperations;
        operations.OfType<Microsoft.EntityFrameworkCore.Migrations.Operations.CreateTableOperation>().Count().ShouldBe(2);
        operations.Any(x => x is Microsoft.EntityFrameworkCore.Migrations.Operations.AlterColumnOperation
            or Microsoft.EntityFrameworkCore.Migrations.Operations.DropTableOperation
            or Microsoft.EntityFrameworkCore.Migrations.Operations.DropColumnOperation).ShouldBeFalse();
        var sql = context.GetService<IMigrator>().GenerateScript("20261216031000_IndependentWorkflowDefinitions", migration.Key);
        sql.ShouldContain("CREATE TABLE [IncomingCorrespondenceRecords]");
        sql.ShouldContain("CREATE UNIQUE INDEX [IX_IncomingCorrespondenceRecords_RequestId]");
        sql.ShouldContain("FOREIGN KEY ([TenantScopeId], [CorrespondenceId])");
        sql.ShouldContain("[CK_CorrespondenceMinuteEntries_Text]");
        context.Database.HasPendingModelChanges().ShouldBeFalse();
        var taskMigration = assembly.Migrations.Single(x => x.Key.EndsWith("_AddCorrespondenceSubmissionReviewTask"));
        var taskSql = context.GetService<IMigrator>().GenerateScript(migration.Key, taskMigration.Key);
        taskSql.ShouldContain("CREATE TABLE [CorrespondenceSubmissionReviewTasks]");
        taskSql.ShouldContain("FOREIGN KEY ([TenantScopeId], [CorrespondenceId])");
        taskSql.ShouldContain("CREATE UNIQUE INDEX [IX_CorrespondenceSubmissionReviewTasks_TenantScopeId_CorrespondenceId]");
        var taskType = context.Model.FindEntityType(typeof(CorrespondenceSubmissionReviewTask));
        taskType.FindProperty(nameof(CorrespondenceSubmissionReviewTask.Revision)).IsConcurrencyToken.ShouldBeTrue();
        var orderedSql = context.GetService<IMigrator>().GenerateScript("20261216025625_AddSlaPolicyCalendarPersistence", taskMigration.Key);
        orderedSql.IndexOf("THROW 51000", StringComparison.Ordinal).ShouldBeLessThan(orderedSql.IndexOf("ALTER TABLE [WfDefinitions] ALTER COLUMN [ServiceId]", StringComparison.Ordinal));
        orderedSql.IndexOf("ALTER TABLE [WfDefinitions] ALTER COLUMN [ServiceId]", StringComparison.Ordinal).ShouldBeLessThan(orderedSql.IndexOf("CREATE TABLE [IncomingCorrespondenceRecords]", StringComparison.Ordinal));
        orderedSql.IndexOf("CREATE TABLE [IncomingCorrespondenceRecords]", StringComparison.Ordinal).ShouldBeLessThan(orderedSql.IndexOf("CREATE TABLE [CorrespondenceSubmissionReviewTasks]", StringComparison.Ordinal));
        var target = assembly.CreateMigration(taskMigration.Value, "Microsoft.EntityFrameworkCore.SqlServer").TargetModel;
        var initialized = context.GetService<IModelRuntimeInitializer>().Initialize(target, designTime: true);
        context.GetService<IMigrationsModelDiffer>().HasDifferences(initialized.GetRelationalModel(), context.GetService<IDesignTimeModel>().Model.GetRelationalModel()).ShouldBeFalse();
    }

    [Fact]
    public void Relational_constraints_protect_uniqueness_and_minute_scope()
    {
        using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        connection.Open();
        connection.CreateCollation("Latin1_General_100_BIN2", string.CompareOrdinal);
        connection.CreateFunction<string, int>("LEN", value => value?.TrimEnd().Length ?? 0);
        using var context = new WorkflowDbContext(new DbContextOptionsBuilder<WorkflowDbContext>().UseSqlite(connection).Options);
        context.Database.EnsureCreated();
        var tenant = Guid.NewGuid(); var other = Guid.NewGuid(); var request = Guid.NewGuid(); var record = Guid.NewGuid();
        void Execute(string sql, params (string, object)[] args)
        {
            using var command = connection.CreateCommand(); command.CommandText = sql;
            foreach (var (name, value) in args) command.Parameters.AddWithValue(name, value ?? DBNull.Value);
            command.ExecuteNonQuery();
        }
        const string auditColumns = "ExtraProperties,ConcurrencyStamp,CreationTime,IsDeleted";
        const string auditValues = "'{}','stamp','2026-01-01',0";
        Execute($"INSERT INTO Requests (Id,TenantId,RequestTitle,RequestType,RequestStatus,ServiceId,DocumentMigrationStatus,{auditColumns}) VALUES ($id,$t,'Subject',2,0,$service,0,{auditValues})", ("$id", request), ("$t", tenant), ("$service", Guid.NewGuid()));
        void Record(Guid id, Guid? scope, Guid requestId) => Execute($"INSERT INTO IncomingCorrespondenceRecords (Id,TenantId,TenantScopeId,RequestId,{auditColumns}) VALUES ($id,$t,$scope,$request,{auditValues})", ("$id", id), ("$t", scope), ("$scope", scope ?? Guid.Empty), ("$request", requestId));
        void Minute(Guid? scope, Guid parent, string text) => Execute($"INSERT INTO CorrespondenceMinuteEntries (Id,TenantId,TenantScopeId,CorrespondenceId,Text,{auditColumns}) VALUES ($id,$t,$scope,$parent,$text,{auditValues})", ("$id", Guid.NewGuid()), ("$t", scope), ("$scope", scope ?? Guid.Empty), ("$parent", parent), ("$text", text));
        Record(record, tenant, request);
        Minute(tenant, record, "Please review");
        var taskId = Guid.NewGuid();
        void ReviewTask(Guid id, Guid scope, Guid parent, long revision) => Execute("INSERT INTO CorrespondenceSubmissionReviewTasks (Id,TenantId,TenantScopeId,CorrespondenceId,Revision,ExtraProperties,ConcurrencyStamp,CreationTime) VALUES ($id,$t,$t,$parent,$revision,'{}','stamp','2026-01-01')", ("$id", id), ("$t", scope), ("$parent", parent), ("$revision", revision));
        ReviewTask(taskId, tenant, record, 0);
        Should.Throw<SqliteException>(() => ReviewTask(Guid.NewGuid(), tenant, record, 0));
        Should.Throw<SqliteException>(() => ReviewTask(Guid.NewGuid(), other, record, 0));
        Should.Throw<SqliteException>(() => ReviewTask(Guid.NewGuid(), tenant, Guid.NewGuid(), -1));
        using (var competing = new WorkflowDbContext(new DbContextOptionsBuilder<WorkflowDbContext>().UseSqlite(connection).Options))
        {
            var first = context.CorrespondenceSubmissionReviewTasks.IgnoreQueryFilters().Single(x => x.Id == taskId);
            var stale = competing.CorrespondenceSubmissionReviewTasks.IgnoreQueryFilters().Single(x => x.Id == taskId);
            context.Entry(first).Property(x => x.Revision).CurrentValue = 1;
            competing.Entry(stale).Property(x => x.Revision).CurrentValue = 1;
            context.SaveChanges();
            Should.Throw<DbUpdateConcurrencyException>(() => competing.SaveChanges());
        }
        Should.Throw<SqliteException>(() => Record(Guid.NewGuid(), tenant, request));
        Should.Throw<SqliteException>(() => Record(Guid.NewGuid(), tenant, Guid.NewGuid()));
        Should.Throw<SqliteException>(() => Minute(other, record, "wrong tenant"));
        Should.Throw<SqliteException>(() => Minute(null, record, "wrong host"));
        Should.Throw<SqliteException>(() => Minute(tenant, record, "   "));
        Should.Throw<SqliteException>(() => Minute(tenant, record, new string('x', 4097)));
        Should.Throw<SqliteException>(() => Execute("UPDATE CorrespondenceMinuteEntries SET TenantId = $other", ("$other", other)));
        Execute("UPDATE IncomingCorrespondenceRecords SET IsDeleted = 1 WHERE Id = $id", ("$id", record));
        Should.Throw<SqliteException>(() => Record(Guid.NewGuid(), tenant, request));
        Should.Throw<SqliteException>(() => Execute("DELETE FROM Requests WHERE Id = $id", ("$id", request)));
    }
}