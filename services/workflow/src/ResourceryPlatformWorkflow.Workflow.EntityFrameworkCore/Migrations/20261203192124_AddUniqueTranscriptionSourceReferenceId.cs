using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResourceryPlatformWorkflow.Workflow.Migrations
{
    /// <inheritdoc />
    public partial class AddUniqueTranscriptionSourceReferenceId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Transcriptions_SourceReferenceId",
                table: "Transcriptions");

            migrationBuilder.CreateIndex(
                name: "IX_Transcriptions_SourceReferenceId",
                table: "Transcriptions",
                column: "SourceReferenceId",
                unique: true,
                filter: "[SourceReferenceId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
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
