using System;
using System.Linq;
using Castle.DynamicProxy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ResourceryPlatformWorkflow.Workflow.Catalogue;
using ResourceryPlatformWorkflow.Workflow.CatalogueImportStaging;
using ResourceryPlatformWorkflow.Workflow.Sla;
using ResourceryPlatformWorkflow.Workflow.WorkflowDefinitions;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Repositories.EntityFrameworkCore;
using Xunit;

namespace ResourceryPlatformWorkflow.Workflow.EntityFrameworkCore;

public class WorkflowRepositoryRegistrationTests : WorkflowEntityFrameworkCoreTestBase
{
    [Fact]
    public void Dbset_discovery_does_not_change_the_sql_server_model()
    {
        using var context = new WorkflowDbContext(new DbContextOptionsBuilder<WorkflowDbContext>()
            .UseSqlServer("Server=localhost;Database=ModelOnly;Trusted_Connection=True;TrustServerCertificate=True")
            .Options);
        Assert.False(context.Database.HasPendingModelChanges());
    }

    [Fact]
    public void Mapped_catalogue_staging_graph_and_sla_entities_have_production_repositories()
    {
        // Build metadata without connecting to SQL Server. The test host depends on the
        // production module and overrides only the provider, not repository registration.
        using var modelContext = new WorkflowDbContext(new DbContextOptionsBuilder<WorkflowDbContext>()
            .UseSqlServer("Server=localhost;Database=ModelOnly;Trusted_Connection=True;TrustServerCertificate=True")
            .Options);
        var groups = new[]
        {
            (Namespace: typeof(CatalogService).Namespace, Count: 10),
            (Namespace: typeof(CatalogueImportBatch).Namespace, Count: 2),
            (Namespace: typeof(WorkflowDefinition).Namespace, Count: 6),
            (Namespace: typeof(SlaPolicy).Namespace, Count: 7)
        };
        var contextSets = DbSetTypes(typeof(WorkflowDbContext));
        var interfaceSets = DbSetTypes(typeof(IWorkflowDbContext));
        using var scope = ServiceProvider.CreateScope();

        foreach (var group in groups)
        {
            var entities = modelContext.Model.GetEntityTypes()
                .Where(entity => entity.ClrType.Namespace == group.Namespace)
                .Select(entity => entity.ClrType).ToArray();
            Assert.Equal(group.Count, entities.Length);
            foreach (var entity in entities)
            {
                Assert.Contains(entity, contextSets);
                Assert.Contains(entity, interfaceSets);
                var repositoryType = typeof(IRepository<,>).MakeGenericType(entity, typeof(Guid));
                var expectedImplementation = typeof(EfCoreRepository<,,>).MakeGenericType(typeof(WorkflowDbContext), entity, typeof(Guid));
                var repository = scope.ServiceProvider.GetRequiredService(repositoryType);
                var target = repository is IProxyTargetAccessor proxy ? proxy.DynProxyGetTarget() : repository;
                Assert.IsAssignableFrom(expectedImplementation, target);
            }
        }
    }

    private static Type[] DbSetTypes(Type contextType) => contextType.GetProperties()
        .Where(property => property.PropertyType.IsGenericType && property.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>))
        .Select(property => property.PropertyType.GenericTypeArguments[0]).ToArray();
}