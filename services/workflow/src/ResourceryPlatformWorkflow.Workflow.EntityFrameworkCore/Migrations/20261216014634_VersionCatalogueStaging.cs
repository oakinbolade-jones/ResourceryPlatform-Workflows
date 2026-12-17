using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResourceryPlatformWorkflow.Workflow.Migrations
{
    /// <inheritdoc />
    public partial class VersionCatalogueStaging : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CatalogueImportBatches_TenantScopeId_FileHash",
                table: "CatalogueImportBatches");

            migrationBuilder.AddColumn<int>(
                name: "SchemaVersion",
                table: "CatalogueImportBatches",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.CreateIndex(
                name: "IX_CatalogueImportBatches_TenantScopeId_FileHash_SchemaVersion",
                table: "CatalogueImportBatches",
                columns: new[] { "TenantScopeId", "FileHash", "SchemaVersion" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CatalogueImportBatches_TenantScopeId_FileHash_SchemaVersion",
                table: "CatalogueImportBatches");

            migrationBuilder.DropColumn(
                name: "SchemaVersion",
                table: "CatalogueImportBatches");

            migrationBuilder.CreateIndex(
                name: "IX_CatalogueImportBatches_TenantScopeId_FileHash",
                table: "CatalogueImportBatches",
                columns: new[] { "TenantScopeId", "FileHash" },
                unique: true);
        }
    }
}
