using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResourceryPlatformWorkflow.Workflow.Migrations
{
    /// <inheritdoc />
    public partial class Distribution : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Transcriptions_SourceReferenceId",
                table: "Transcriptions");

            migrationBuilder.CreateTable(
                name: "TranscriptionDistributions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Email = table.Column<string>(type: "nvarchar(320)", maxLength: 320, nullable: false),
                    FirstName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Surname = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PhoneNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    ReceivesCompletionNotification = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_TranscriptionDistributions", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Transcriptions_SourceReferenceId",
                table: "Transcriptions",
                column: "SourceReferenceId",
                unique: true,
                filter: "[SourceReferenceId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TranscriptionDistributions_Email",
                table: "TranscriptionDistributions",
                column: "Email");

            migrationBuilder.CreateIndex(
                name: "IX_TranscriptionDistributions_TenantId",
                table: "TranscriptionDistributions",
                column: "TenantId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TranscriptionDistributions");

            migrationBuilder.DropIndex(
                name: "IX_Transcriptions_SourceReferenceId",
                table: "Transcriptions");

            migrationBuilder.CreateIndex(
                name: "IX_Transcriptions_SourceReferenceId",
                table: "Transcriptions",
                column: "SourceReferenceId");
        }
    }
}
