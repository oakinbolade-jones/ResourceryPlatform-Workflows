using System;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ResourceryPlatformWorkflow.Workflow.EntityFrameworkCore;

#nullable disable

namespace ResourceryPlatformWorkflow.Workflow.Migrations;

[DbContext(typeof(WorkflowDbContext))]
[Migration("20261216031000_IndependentWorkflowDefinitions")]
public partial class IndependentWorkflowDefinitions : Migration
{
    // Reuse the preceding frozen designer, not the mutable current snapshot.
    private sealed class PreviousModel : AddSlaPolicyCalendarPersistence
    {
        public void Build(ModelBuilder builder) => base.BuildTargetModel(builder);
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder)
    {
        new PreviousModel().Build(modelBuilder);
        var definition = modelBuilder.Entity("ResourceryPlatformWorkflow.Workflow.WorkflowDefinitions.WorkflowDefinition");
        var oldService = definition.Metadata.FindProperty("ServiceId");
        var oldKey = definition.Metadata.FindKey(new[] { definition.Metadata.FindProperty("TenantScopeId"), oldService, definition.Metadata.FindProperty("Id") });
        definition.Metadata.RemoveKey(oldKey);
        foreach (var foreignKey in definition.Metadata.GetForeignKeys().Where(x => x.Properties.Contains(oldService)).ToArray())
            definition.Metadata.RemoveForeignKey(foreignKey);
        foreach (var index in definition.Metadata.GetIndexes().Where(x => x.Properties.Contains(oldService)).ToArray())
            definition.Metadata.RemoveIndex(index);
        definition.Metadata.RemoveProperty(oldService);
        definition.Property<Guid?>("ServiceId").HasColumnType("uniqueidentifier").IsRequired(false);
        definition.HasIndex("TenantScopeId", "Code", "Version").IsUnique().HasDatabaseName("UX_WfDefinitions_Identity");
        definition.HasIndex("TenantScopeId", "ServiceId", "Status", "IsActive", "Code", "Version").HasDatabaseName("IX_WfDefinitions_ServiceStatus");
        definition.HasOne("ResourceryPlatformWorkflow.Workflow.Catalogue.CatalogService", null).WithMany()
            .HasForeignKey("TenantScopeId", "ServiceId").HasPrincipalKey("TenantScopeId", "Id").OnDelete(DeleteBehavior.Restrict).IsRequired(false);
    }

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Keep the table locked until the migration transaction commits, so a concurrent
        // writer cannot introduce a conflict after the preflight and before index creation.
        // Include soft-deleted definitions: the old and new identity indexes are unfiltered.
        migrationBuilder.Sql("""
            IF EXISTS (
                SELECT 1 FROM [WfDefinitions] WITH (TABLOCKX, HOLDLOCK)
                GROUP BY [TenantScopeId], [Code], [Version]
                HAVING COUNT_BIG(*) > 1
            )
                THROW 51000, 'Independent workflow definition migration blocked: duplicate TenantScopeId, Code and Version, including deleted rows. Resolve conflicts without deleting data and retry.', 1;
            """);

        migrationBuilder.DropForeignKey(name: "FK_WfDefinitions_WfCatalogServices_TenantScopeId_ServiceId", table: "WfDefinitions");
        migrationBuilder.DropUniqueConstraint(name: "AK_WfDefinitions_TenantScopeId_ServiceId_Id", table: "WfDefinitions");
        migrationBuilder.DropIndex(name: "UX_WfDefinitions_Identity", table: "WfDefinitions");
        migrationBuilder.DropIndex(name: "IX_WfDefinitions_ServiceStatus", table: "WfDefinitions");

        migrationBuilder.AlterColumn<Guid>(name: "ServiceId", table: "WfDefinitions", type: "uniqueidentifier", nullable: true,
            oldClrType: typeof(Guid), oldType: "uniqueidentifier");
        migrationBuilder.CreateIndex(name: "UX_WfDefinitions_Identity", table: "WfDefinitions",
            columns: new[] { "TenantScopeId", "Code", "Version" }, unique: true);
        migrationBuilder.CreateIndex(name: "IX_WfDefinitions_ServiceStatus", table: "WfDefinitions",
            columns: new[] { "TenantScopeId", "ServiceId", "Status", "IsActive", "Code", "Version" });
        migrationBuilder.AddForeignKey(name: "FK_WfDefinitions_WfCatalogServices_TenantScopeId_ServiceId", table: "WfDefinitions",
            columns: new[] { "TenantScopeId", "ServiceId" }, principalTable: "WfCatalogServices",
            principalColumns: new[] { "TenantScopeId", "Id" }, onDelete: ReferentialAction.Restrict);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Reverting independent workflow definitions could lose unbound definitions or identity changes.");
}