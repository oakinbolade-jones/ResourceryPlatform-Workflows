using System;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ResourceryPlatformWorkflow.Workflow.CatalogueImportStaging;
using Shouldly;
using Xunit;

namespace ResourceryPlatformWorkflow.Workflow.EntityFrameworkCore;

public class CatalogueImportStagingModelTests
{
    [Fact]
    public void Tenant_hash_unique_and_rows_preserve_duplicate_source_keys()
    {
        using var connection = Open();
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        var id = Guid.NewGuid();
        InsertBatch(connection, id, a, "HASH");
        Should.Throw<SqliteException>(() => InsertBatch(connection, Guid.NewGuid(), a, "HASH"));
        InsertBatch(connection, Guid.NewGuid(), a, "CHANGED");
        InsertBatch(connection, Guid.NewGuid(), a, "HASH", 2);
        Should.Throw<SqliteException>(() => InsertBatch(connection, Guid.NewGuid(), a, "HASH", 2));
        InsertBatch(connection, Guid.NewGuid(), b, "HASH");
        InsertBatch(connection, Guid.NewGuid(), null, "HASH");
        Should.Throw<SqliteException>(() => InsertBatch(connection, Guid.NewGuid(), null, "HASH"));
        InsertRow(connection, id, a, 0);
        InsertRow(connection, id, a, 1);
        Should.Throw<SqliteException>(() => InsertRow(connection, id, a, 1));
        Should.Throw<SqliteException>(() => InsertRow(connection, id, b, 2));
    }

    [Fact]
    public void Failed_transaction_rolls_back_batch_and_rows()
    {
        using var connection = Open();
        var id = Guid.NewGuid();
        var tenant = Guid.NewGuid();
        using (var tx = connection.BeginTransaction())
        {
            InsertBatch(connection, id, tenant, "HASH");
            InsertRow(connection, id, tenant, 0);
            tx.Rollback();
        }
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM CatalogueImportBatches";
        ((long)command.ExecuteScalar()).ShouldBe(0);
    }

    private static SqliteConnection Open()
    {
        var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        connection.Open();
        connection.CreateCollation("Latin1_General_100_BIN2", (l, r) => string.CompareOrdinal(l, r));
        connection.CreateFunction<string, int>("LEN", value => value?.TrimEnd().Length ?? 0);
        using var context = new WorkflowDbContext(new DbContextOptionsBuilder<WorkflowDbContext>().UseSqlite(connection).Options);
        context.Database.EnsureCreated();
        return connection;
    }

    private static void InsertBatch(SqliteConnection connection, Guid id, Guid? tenant, string hash, int version = 1)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO CatalogueImportBatches (Id,TenantId,TenantScopeId,FileHash,SchemaVersion,WorkbookContent,IssuesJson,RowCount,ExtraProperties,ConcurrencyStamp,CreationTime) VALUES ($id,$tenant,$scope,$hash,$version,X'01','[]',0,'{}','stamp','2026-01-01')";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$tenant", tenant.HasValue ? tenant.Value : DBNull.Value);
        command.Parameters.AddWithValue("$scope", tenant ?? Guid.Empty);
        command.Parameters.AddWithValue("$hash", hash);
        command.Parameters.AddWithValue("$version", version);
        command.ExecuteNonQuery();
    }

    private static void InsertRow(SqliteConnection connection, Guid batch, Guid tenant, int ordinal)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO CatalogueImportRows (Id,TenantId,TenantScopeId,BatchId,Ordinal,Sheet,SourceRow,PayloadJson,IssuesJson) VALUES ($id,$tenant,$tenant,$batch,$ordinal,'WorkflowSteps',23,'{}','[]')";
        command.Parameters.AddWithValue("$id", Guid.NewGuid());
        command.Parameters.AddWithValue("$tenant", tenant);
        command.Parameters.AddWithValue("$batch", batch);
        command.Parameters.AddWithValue("$ordinal", ordinal);
        command.ExecuteNonQuery();
    }
}