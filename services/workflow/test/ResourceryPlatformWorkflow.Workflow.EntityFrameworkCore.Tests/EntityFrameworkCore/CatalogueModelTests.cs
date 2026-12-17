using System;
using System.Linq;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using NSubstitute;
using ResourceryPlatformWorkflow.Workflow.Catalogue;
using Shouldly;
using Volo.Abp.MultiTenancy;
using Xunit;

namespace ResourceryPlatformWorkflow.Workflow.EntityFrameworkCore;

public class CatalogueModelTests
{
    private static WorkflowDbContext CreateContext() => new(new DbContextOptionsBuilder<WorkflowDbContext>()
        .UseSqlServer("Server=localhost;Database=ModelOnly;Trusted_Connection=True;TrustServerCertificate=True")
        .Options);

    [Fact]
    public void Constructors_derive_host_and_tenant_scope_and_reject_sentinel()
    {
        var tenant = Substitute.For<ICurrentTenant>();
        var host = new LocalizationResource(Guid.NewGuid(), tenant, "  Example.Key ", "title");
        host.TenantScopeId.ShouldBe(Guid.Empty);
        host.ResourceKey.ShouldBe("example.key");
        var tenantId = Guid.NewGuid();
        tenant.Id.Returns(tenantId);
        var scoped = new LocalizationResource(Guid.NewGuid(), tenant, "key", "title");
        scoped.TenantId.ShouldBe(tenantId);
        scoped.TenantScopeId.ShouldBe(tenantId);
        tenant.Id.Returns(Guid.Empty);
        Should.Throw<ArgumentException>(() => new LocalizationResource(Guid.NewGuid(), tenant, "key", "title"));
    }

    [Fact]
    public void Model_has_scope_checks_and_scoped_restrictive_foreign_keys()
    {
        using var context = CreateContext();
        var model = context.GetService<IDesignTimeModel>().Model;
        var entities = model.GetEntityTypes().Where(x => x.ClrType.Namespace == typeof(CatalogService).Namespace).ToArray();
        entities.Length.ShouldBe(10);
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
        var service = model.FindEntityType(typeof(CatalogService));
        service.FindProperty(nameof(CatalogService.RowVersion)).IsConcurrencyToken.ShouldBeTrue();
        service.GetIndexes().Single(i => i.Properties.Any(p => p.Name == nameof(CatalogService.LegacyServiceId))).GetFilter().ShouldBe("[LegacyServiceId] IS NOT NULL");
    }

    [Fact]
    public void Sql_server_ddl_contains_scope_and_localization_foreign_keys()
    {
        using var context = CreateContext();
        var sql = context.Database.GenerateCreateScript();
        sql.ShouldContain("CK_WfCatalogServices_Scope");
        sql.ShouldContain("FOREIGN KEY ([TenantScopeId], [TitleKey])");
        sql.ShouldContain("Latin1_General_100_BIN2");
        sql.ShouldContain("[LegacyServiceId] IS NOT NULL");
    }

    [Fact]
    public void Database_rejects_cross_tenant_reference_and_scope_mismatch()
    {
        using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        connection.Open();
        connection.CreateCollation("Latin1_General_100_BIN2", (left, right) => string.CompareOrdinal(left, right));
        connection.CreateFunction<string, int>("LEN", value => value?.TrimEnd().Length ?? 0);
        using var context = new WorkflowDbContext(new DbContextOptionsBuilder<WorkflowDbContext>().UseSqlite(connection).Options);
        context.Database.EnsureCreated();
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO WfLocalizationResources (Id,TenantId,TenantScopeId,ResourceKey,ResourceKind,IsLocked,ExtraProperties,ConcurrencyStamp,CreationTime,IsDeleted) VALUES ($id,$tenant,$scope,'key','title',0,'{}','stamp','2026-01-01',0)";
        command.Parameters.AddWithValue("$id", Guid.NewGuid());
        command.Parameters.AddWithValue("$tenant", a);
        command.Parameters.AddWithValue("$scope", a);
        command.ExecuteNonQuery().ShouldBe(1);
        command.Parameters["$id"].Value = Guid.NewGuid();
        command.Parameters["$scope"].Value = b;
        Should.Throw<SqliteException>(() => command.ExecuteNonQuery());
        command.Parameters.Clear();
        command.CommandText = "INSERT INTO WfLocalizationEntries (Id,TenantId,TenantScopeId,ResourceKey,Culture,Value,ExtraProperties,ConcurrencyStamp,CreationTime,IsDeleted) VALUES ($id,$tenant,$tenant,'key','en','value','{}','stamp','2026-01-01',0)";
        command.Parameters.AddWithValue("$id", Guid.NewGuid());
        command.Parameters.AddWithValue("$tenant", b);
        Should.Throw<SqliteException>(() => command.ExecuteNonQuery());
    }
}