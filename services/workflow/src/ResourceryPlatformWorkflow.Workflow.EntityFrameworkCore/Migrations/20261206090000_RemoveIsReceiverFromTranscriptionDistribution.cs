using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResourceryPlatformWorkflow.Workflow.Migrations;

public partial class RemoveIsReceiverFromTranscriptionDistribution : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "IsReceiver",
            table: "TranscriptionDistributions");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "IsReceiver",
            table: "TranscriptionDistributions",
            type: "bit",
            nullable: false,
            defaultValue: false);
    }
}
