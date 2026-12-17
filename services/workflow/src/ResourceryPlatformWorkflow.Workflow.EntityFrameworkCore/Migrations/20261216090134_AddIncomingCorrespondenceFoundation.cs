using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResourceryPlatformWorkflow.Workflow.Migrations
{
    /// <inheritdoc />
    public partial class AddIncomingCorrespondenceFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "IncomingCorrespondenceRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IncomingCorrespondenceRecords", x => x.Id);
                    table.UniqueConstraint("AK_IncomingCorrespondenceRecords_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.CheckConstraint("CK_IncomingCorrespondenceRecords_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                    table.ForeignKey(
                        name: "FK_IncomingCorrespondenceRecords_Requests_RequestId",
                        column: x => x.RequestId,
                        principalTable: "Requests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CorrespondenceMinuteEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CorrespondenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Text = table.Column<string>(type: "nvarchar(max)", maxLength: 4096, nullable: false),
                    ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CorrespondenceMinuteEntries", x => x.Id);
                    table.CheckConstraint("CK_CorrespondenceMinuteEntries_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                    table.CheckConstraint("CK_CorrespondenceMinuteEntries_Text", "LEN(LTRIM(RTRIM([Text]))) > 0 AND LEN([Text]) <= 4096");
                    table.ForeignKey(
                        name: "FK_CorrespondenceMinuteEntries_IncomingCorrespondenceRecords_TenantScopeId_CorrespondenceId",
                        columns: x => new { x.TenantScopeId, x.CorrespondenceId },
                        principalTable: "IncomingCorrespondenceRecords",
                        principalColumns: new[] { "TenantScopeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CorrespondenceMinuteEntries_TenantId",
                table: "CorrespondenceMinuteEntries",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_CorrespondenceMinuteEntries_TenantScopeId_CorrespondenceId",
                table: "CorrespondenceMinuteEntries",
                columns: new[] { "TenantScopeId", "CorrespondenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_IncomingCorrespondenceRecords_RequestId",
                table: "IncomingCorrespondenceRecords",
                column: "RequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IncomingCorrespondenceRecords_TenantId",
                table: "IncomingCorrespondenceRecords",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CorrespondenceMinuteEntries");

            migrationBuilder.DropTable(
                name: "IncomingCorrespondenceRecords");
        }
    }
}
