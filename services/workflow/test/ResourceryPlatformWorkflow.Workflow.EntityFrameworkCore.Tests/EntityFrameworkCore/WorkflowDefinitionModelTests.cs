using System;
using System.Linq;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using NSubstitute;
using ResourceryPlatformWorkflow.Workflow.WorkflowDefinitions;
using Shouldly;
using Volo.Abp.MultiTenancy;
using Xunit;

namespace ResourceryPlatformWorkflow.Workflow.EntityFrameworkCore;

public class WorkflowDefinitionModelTests
{
    [Fact]
    public void Definition_is_created_as_inactive_draft_in_ambient_scope()
    {
        var tenant = Substitute.For<ICurrentTenant>();
        var tenantId = Guid.NewGuid(); tenant.Id.Returns(tenantId);
        var definition = new WorkflowDefinition(Guid.NewGuid(), tenant, Guid.NewGuid(), " Code ", " Name ", 1);
        definition.TenantScopeId.ShouldBe(tenantId);
        definition.Code.ShouldBe("code");
        definition.Status.ShouldBe(DefinitionStatus.Draft);
        definition.IsActive.ShouldBeFalse();
        tenant.Id.Returns(Guid.Empty);
        Should.Throw<ArgumentException>(() => new WorkflowDefinition(Guid.NewGuid(), tenant, Guid.NewGuid(), "x", "y", 1));
    }

    [Fact]
    public void Sql_server_model_enforces_tenant_and_definition_ownership()
    {
        using var context = new WorkflowDbContext(new DbContextOptionsBuilder<WorkflowDbContext>().UseSqlServer("Server=localhost;Database=ModelOnly;Trusted_Connection=True;TrustServerCertificate=True").Options);
        var model = context.GetService<IDesignTimeModel>().Model;
        var entities = model.GetEntityTypes().Where(e => e.ClrType.Namespace == typeof(WorkflowDefinition).Namespace).ToArray();
        entities.Length.ShouldBe(6);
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
        model.FindEntityType(typeof(WorkflowDefinition)).FindProperty(nameof(WorkflowDefinition.RowVersion)).IsConcurrencyToken.ShouldBeTrue();
        var definition = model.FindEntityType(typeof(WorkflowDefinition));
        definition.FindProperty(nameof(WorkflowDefinition.ServiceId)).IsNullable.ShouldBeTrue();
        var identity = definition.GetIndexes().Single(x => x.GetDatabaseName() == "UX_WfDefinitions_Identity");
        identity.IsUnique.ShouldBeTrue();
        identity.Properties.Select(x => x.Name).ShouldBe(new[] { "TenantScopeId", "Code", "Version" });
        identity.GetFilter().ShouldBeNull();
        var serviceFk = definition.GetForeignKeys().Single(x => x.Properties.Any(p => p.Name == "ServiceId"));
        serviceFk.IsRequired.ShouldBeFalse();
        var sql = context.Database.GenerateCreateScript();
        sql.ShouldContain("FOREIGN KEY ([TenantScopeId], [DefinitionId], [FromStepId])");
        sql.ShouldContain("FOREIGN KEY ([TenantScopeId], [DefinitionId], [ConditionSetId])");
        sql.ShouldContain("FOREIGN KEY ([TenantScopeId], [ConditionSetId], [ParentNodeId])");
        sql.ShouldContain("[IsDefault] = 1 AND [IsDeleted] = 0");
        sql.ShouldContain("rowversion");
        sql.ShouldContain("CK_WfConditionNodes_Shape");
    }

    [Fact]
    public void Migration_script_guards_conflicts_before_changing_schema()
    {
        using var context = new WorkflowDbContext(new DbContextOptionsBuilder<WorkflowDbContext>().UseSqlServer("Server=localhost;Database=ModelOnly;Trusted_Connection=True;TrustServerCertificate=True").Options);
        var sql = context.GetService<IMigrator>().GenerateScript("20261216025625_AddSlaPolicyCalendarPersistence", "20261216031000_IndependentWorkflowDefinitions");
        sql.ShouldContain("WITH (TABLOCKX, HOLDLOCK)");
        sql.ShouldContain("GROUP BY [TenantScopeId], [Code], [Version]");
        sql.ShouldContain("THROW 51000");
        sql.IndexOf("THROW 51000", StringComparison.Ordinal).ShouldBeLessThan(sql.IndexOf("DROP CONSTRAINT", StringComparison.Ordinal));
        sql.ShouldContain("[ServiceId] uniqueidentifier NULL");
        sql.ShouldContain("CREATE UNIQUE INDEX [UX_WfDefinitions_Identity] ON [WfDefinitions] ([TenantScopeId], [Code], [Version])");
        sql.ShouldContain("FOREIGN KEY ([TenantScopeId], [ServiceId])");
    }

    [Fact]
    public void Definition_metadata_matches_snapshot_and_frozen_migration_target()
    {
        using var context = new WorkflowDbContext(new DbContextOptionsBuilder<WorkflowDbContext>().UseSqlServer("Server=localhost;Database=ModelOnly;Trusted_Connection=True;TrustServerCertificate=True").Options);
        var assembly = context.GetService<IMigrationsAssembly>();
        var target = assembly.CreateMigration(assembly.Migrations["20261216031000_IndependentWorkflowDefinitions"], "Microsoft.EntityFrameworkCore.SqlServer").TargetModel;
        var snapshot = assembly.ModelSnapshot.Model;
        foreach (var model in new[] { target, snapshot })
        {
            var entity = model.FindEntityType(typeof(WorkflowDefinition).FullName);
            entity.FindProperty("ServiceId").IsNullable.ShouldBeTrue();
            entity.GetKeys().Any(k => k.Properties.Any(p => p.Name == "ServiceId")).ShouldBeFalse();
            var identity = entity.GetIndexes().Single(i => i.GetDatabaseName() == "UX_WfDefinitions_Identity");
            identity.Properties.Select(p => p.Name).ShouldBe(new[] { "TenantScopeId", "Code", "Version" });
            identity.IsUnique.ShouldBeTrue();
            entity.GetForeignKeys().Single(fk => fk.Properties.Any(p => p.Name == "ServiceId")).IsRequired.ShouldBeFalse();
        }
        context.Database.HasPendingModelChanges().ShouldBeFalse();
        // Later migrations may add unrelated entities; the frozen definition metadata above
        // remains the compatibility assertion for this historical target.
    }

    [Fact]
    public void Independent_identity_and_optional_scoped_binding_are_enforced()
    {
        using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        connection.Open();
        connection.CreateCollation("Latin1_General_100_BIN2", string.CompareOrdinal);
        connection.CreateFunction<string, int>("LEN", value => value?.TrimEnd().Length ?? 0);
        using var context = new WorkflowDbContext(new DbContextOptionsBuilder<WorkflowDbContext>().UseSqlite(connection).Options);
        context.Database.EnsureCreated();
        var tenant = Guid.NewGuid(); var other = Guid.NewGuid(); var service = Guid.NewGuid(); var secondService = Guid.NewGuid(); var otherService = Guid.NewGuid();
        void Execute(string sql, params (string, object)[] args)
        {
            using var command = connection.CreateCommand(); command.CommandText = sql;
            foreach (var (name, value) in args) command.Parameters.AddWithValue(name, value ?? DBNull.Value);
            command.ExecuteNonQuery();
        }
        const string ac = "ExtraProperties,ConcurrencyStamp,CreationTime,IsDeleted";
        const string av = "'{}','stamp','2026-01-01',0";
        void Resource(Guid? scope) => Execute($"INSERT INTO WfLocalizationResources (Id,TenantId,TenantScopeId,ResourceKey,ResourceKind,IsLocked,{ac}) VALUES ($id,$tenant,$scope,'key','title',0,{av})", ("$id", Guid.NewGuid()), ("$tenant", scope), ("$scope", scope ?? Guid.Empty));
        void Service(Guid scope, Guid id, string code) => Execute($"INSERT INTO WfCatalogServices (Id,TenantId,TenantScopeId,Code,TitleKey,ActivitiesKey,OrganizationUnitId,IsActive,DisplayOrder,RowVersion,{ac}) VALUES ($id,$t,$t,$code,'key','key',$ou,0,1,$rv,{av})", ("$id", id), ("$t", scope), ("$code", code), ("$ou", Guid.NewGuid()), ("$rv", new byte[8]));
        void Definition(Guid? scope, Guid? serviceId, string code, int version, bool deleted = false) => Execute("INSERT INTO WfDefinitions (Id,TenantId,TenantScopeId,ServiceId,Code,NameKey,Version,Status,IsActive,RowVersion,ExtraProperties,ConcurrencyStamp,CreationTime,IsDeleted) VALUES ($id,$tenant,$scope,$service,$code,'key',$version,0,0,$rv,'{}','stamp','2026-01-01',$deleted)", ("$id", Guid.NewGuid()), ("$tenant", scope), ("$scope", scope ?? Guid.Empty), ("$service", serviceId), ("$code", code), ("$version", version), ("$rv", new byte[8]), ("$deleted", deleted));
        Resource(null); Resource(tenant); Resource(other);
        Service(tenant, service, "one"); Service(tenant, secondService, "two"); Service(other, otherService, "three");
        Definition(tenant, null, "flow", 1);
        Should.Throw<SqliteException>(() => Definition(tenant, service, "flow", 1));
        Definition(tenant, service, "flow", 2);
        Should.Throw<SqliteException>(() => Definition(tenant, null, "flow", 2));
        Should.Throw<SqliteException>(() => Definition(tenant, secondService, "flow", 2));
        Definition(other, otherService, "flow", 1);
        Definition(null, null, "flow", 1);
        Should.Throw<SqliteException>(() => Definition(null, null, "flow", 1));
        Definition(tenant, null, "deleted", 1, deleted: true);
        Should.Throw<SqliteException>(() => Definition(tenant, null, "deleted", 1));
        Should.Throw<SqliteException>(() => Definition(tenant, otherService, "cross-scope", 1));
        Should.Throw<SqliteException>(() => Definition(tenant, Guid.NewGuid(), "missing-service", 1));
    }

    [Fact]
    public void Relational_constraints_reject_cross_scope_cross_graph_and_cross_tree_links()
    {
        using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        connection.Open();
        connection.CreateCollation("Latin1_General_100_BIN2", string.CompareOrdinal);
        connection.CreateFunction<string, int>("LEN", value => value?.TrimEnd().Length ?? 0);
        using var context = new WorkflowDbContext(new DbContextOptionsBuilder<WorkflowDbContext>().UseSqlite(connection).Options);
        context.Database.EnsureCreated();
        var tenant = Guid.NewGuid(); var otherTenant = Guid.NewGuid();
        var service = Guid.NewGuid(); var d1 = Guid.NewGuid(); var d2 = Guid.NewGuid(); var step1 = Guid.NewGuid(); var step2 = Guid.NewGuid();
        var set1 = Guid.NewGuid(); var set2 = Guid.NewGuid(); var parent = Guid.NewGuid();
        void Execute(string sql, params (string, object)[] args)
        {
            using var command = connection.CreateCommand(); command.CommandText = sql;
            foreach (var (name, value) in args) command.Parameters.AddWithValue(name, value);
            command.ExecuteNonQuery();
        }
        const string auditColumns = "ExtraProperties,ConcurrencyStamp,CreationTime,IsDeleted";
        const string auditValues = "'{}','stamp','2026-01-01',0";
        Execute($"INSERT INTO WfLocalizationResources (Id,TenantId,TenantScopeId,ResourceKey,ResourceKind,IsLocked,{auditColumns}) VALUES ($id,$t,$t,'key','title',0,{auditValues})", ("$id", Guid.NewGuid()), ("$t", tenant));
        Execute($"INSERT INTO WfCatalogServices (Id,TenantId,TenantScopeId,Code,TitleKey,ActivitiesKey,OrganizationUnitId,IsActive,DisplayOrder,RowVersion,{auditColumns}) VALUES ($id,$t,$t,'service','key','key',$ou,0,1,$rv,{auditValues})", ("$id", service), ("$t", tenant), ("$ou", Guid.NewGuid()), ("$rv", new byte[8]));
        void Definition(Guid id, Guid scope, string code) => Execute($"INSERT INTO WfDefinitions (Id,TenantId,TenantScopeId,ServiceId,Code,NameKey,Version,Status,IsActive,RowVersion,{auditColumns}) VALUES ($id,$t,$t,$service,$code,'key',1,0,0,$rv,{auditValues})", ("$id", id), ("$t", scope), ("$service", service), ("$code", code), ("$rv", new byte[8]));
        Definition(d1, tenant, "first"); Definition(d2, tenant, "second");
        Should.Throw<SqliteException>(() => Definition(Guid.NewGuid(), otherTenant, "wrongtenant"));
        void Step(Guid id, Guid definition) => Execute($"INSERT INTO WfSteps (Id,TenantId,TenantScopeId,DefinitionId,Code,TitleKey,StepType,Sequence,IsMandatory,AllowReassignment,IsActive,{auditColumns}) VALUES ($id,$t,$t,$d,'step','key',1,1,1,0,1,{auditValues})", ("$id", id), ("$t", tenant), ("$d", definition));
        Step(step1, d1); Step(step2, d2);
        Should.Throw<SqliteException>(() => Execute("UPDATE WfSteps SET StepType = 7, MatchingParallelStepId = $other WHERE Id = $id", ("$other", step2), ("$id", step1)));
        Should.Throw<SqliteException>(() => Execute("UPDATE WfSteps SET TenantScopeId = $other WHERE Id = $id", ("$other", otherTenant), ("$id", step1)));
        void Set(Guid id, Guid definition) => Execute($"INSERT INTO WfConditionSets (Id,TenantId,TenantScopeId,DefinitionId,Code,{auditColumns}) VALUES ($id,$t,$t,$d,'set',{auditValues})", ("$id", id), ("$t", tenant), ("$d", definition));
        Set(set1, d1); Set(set2, d2);
        void Transition(Guid from, Guid to, Guid condition) => Execute($"INSERT INTO WfTransitions (Id,TenantId,TenantScopeId,DefinitionId,Code,FromStepId,ToStepId,ActionCode,ConditionSetId,Priority,IsDefault,{auditColumns}) VALUES ($id,$t,$t,$d,'transition',$from,$to,'act',$set,1,0,{auditValues})", ("$id", Guid.NewGuid()), ("$t", tenant), ("$d", d1), ("$from", from), ("$to", to), ("$set", condition));
        Should.Throw<SqliteException>(() => Transition(step1, step2, set1));
        Should.Throw<SqliteException>(() => Transition(step1, step1, set2));
        Transition(step1, step1, set1);
        Should.Throw<SqliteException>(() => Transition(step1, step1, set1));
        Execute("UPDATE WfTransitions SET IsDefault = 1 WHERE DefinitionId = $d", ("$d", d1));
        Should.Throw<SqliteException>(() => Execute($"INSERT INTO WfTransitions (Id,TenantId,TenantScopeId,DefinitionId,Code,FromStepId,ToStepId,ActionCode,Priority,IsDefault,{auditColumns}) VALUES ($id,$t,$t,$d,'another',$step,$step,'act',2,1,{auditValues})", ("$id", Guid.NewGuid()), ("$t", tenant), ("$d", d1), ("$step", step1)));
        Should.Throw<SqliteException>(() => Execute($"INSERT INTO WfStepRoles (Id,TenantId,TenantScopeId,DefinitionId,StepId,RoleId,IsRequired,AssignmentMode,OrganizationScopeMode,{auditColumns}) VALUES ($id,$t,$t,$d,$step,$role,1,0,0,{auditValues})", ("$id", Guid.NewGuid()), ("$t", tenant), ("$d", d1), ("$step", step2), ("$role", Guid.NewGuid())));
        void Node(Guid id, Guid set, object parentId) => Execute($"INSERT INTO WfConditionNodes (Id,TenantId,TenantScopeId,ConditionSetId,ParentNodeId,SortOrder,NodeType,{auditColumns}) VALUES ($id,$t,$t,$set,$parent,1,0,{auditValues})", ("$id", id), ("$t", tenant), ("$set", set), ("$parent", parentId));
        Node(parent, set1, DBNull.Value);
        Should.Throw<SqliteException>(() => Node(Guid.NewGuid(), set2, parent));
        Should.Throw<SqliteException>(() => Execute("UPDATE WfConditionNodes SET NodeType = 3 WHERE Id = $id", ("$id", parent)));
        Should.Throw<SqliteException>(() => Execute("DELETE FROM WfSteps WHERE Id = $id", ("$id", step1)));
    }
}