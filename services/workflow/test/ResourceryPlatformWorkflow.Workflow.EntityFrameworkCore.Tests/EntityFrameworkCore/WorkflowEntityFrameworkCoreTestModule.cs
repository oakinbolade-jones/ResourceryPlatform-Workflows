using System;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Sqlite;
using Volo.Abp.Modularity;
using Volo.Abp.PermissionManagement;
using Volo.Abp.PermissionManagement.EntityFrameworkCore;
using Volo.Abp.Uow;

namespace ResourceryPlatformWorkflow.Workflow.EntityFrameworkCore;

[DependsOn(typeof(WorkflowTestBaseModule))]
[DependsOn(typeof(WorkflowEntityFrameworkCoreModule))]
[DependsOn(typeof(AbpEntityFrameworkCoreSqliteModule))]
[DependsOn(typeof(AbpPermissionManagementEntityFrameworkCoreModule))]
public class WorkflowEntityFrameworkCoreTestModule : AbpModule
{
    private SqliteConnection _sqliteConnection;

    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        var sqliteConnection = _sqliteConnection = CreateDatabaseAndGetConnection();

        Configure<AbpDbContextOptions>(options =>
        {
            options.Configure(abpDbContextConfigurationContext =>
            {
                abpDbContextConfigurationContext.DbContextOptions.UseSqlite(sqliteConnection);
            });
        });

        // The test host uses static definitions and must not run a background database initializer.
        Configure<PermissionManagementOptions>(options =>
        {
            options.SaveStaticPermissionsToDatabase = false;
            options.IsDynamicPermissionStoreEnabled = false;
        });

        context.Services.AddAlwaysDisableUnitOfWorkTransaction();
    }

    public override void OnApplicationShutdown(ApplicationShutdownContext context)
    {
        _sqliteConnection?.Dispose();
    }

    private static SqliteConnection CreateDatabaseAndGetConnection()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        // SQLite is only a compatibility test provider; SQL Server enforces these in production.
        connection.CreateCollation("Latin1_General_100_BIN2", (left, right) => string.CompareOrdinal(left, right));
        connection.CreateFunction<string, int>("LEN", value => value?.TrimEnd().Length ?? 0);

        using var workflowContext = new WorkflowDbContext(
            new DbContextOptionsBuilder<WorkflowDbContext>().UseSqlite(connection).Options
        );
        workflowContext.GetService<IRelationalDatabaseCreator>().CreateTables();

        using var permissionContext = new PermissionManagementDbContext(
            new DbContextOptionsBuilder<PermissionManagementDbContext>().UseSqlite(connection).Options
        );
        permissionContext.GetService<IRelationalDatabaseCreator>().CreateTables();

        return connection;
    }
}
