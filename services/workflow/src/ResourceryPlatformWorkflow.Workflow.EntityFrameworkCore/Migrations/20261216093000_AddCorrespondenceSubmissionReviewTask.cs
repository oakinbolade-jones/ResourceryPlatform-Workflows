using System;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using ResourceryPlatformWorkflow.Workflow.EntityFrameworkCore;

#nullable disable

namespace ResourceryPlatformWorkflow.Workflow.Migrations;

[DbContext(typeof(WorkflowDbContext))]
[Migration("20261216093000_AddCorrespondenceSubmissionReviewTask")]
public partial class AddCorrespondenceSubmissionReviewTask : Migration
{
    private sealed class PreviousModel : AddIncomingCorrespondenceFoundation
    {
        public void Build(ModelBuilder builder) => base.BuildTargetModel(builder);
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder)
    {
        new PreviousModel().Build(modelBuilder);
        AddFrozenTaskModel(modelBuilder);
    }

    // Frozen migration metadata; never change this when the runtime entity evolves.
    internal static void AddFrozenTaskModel(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity("ResourceryPlatformWorkflow.Workflow.IncomingCorrespondences.CorrespondenceSubmissionReviewTask", b =>
        {
            b.Property<Guid>("Id").HasColumnType("uniqueidentifier");
            b.Property<string>("ConcurrencyStamp").IsConcurrencyToken().IsRequired().HasMaxLength(40).HasColumnType("nvarchar(40)").HasColumnName("ConcurrencyStamp");
            b.Property<Guid>("CorrespondenceId").HasColumnType("uniqueidentifier");
            b.Property<DateTime>("CreationTime").HasColumnType("datetime2").HasColumnName("CreationTime");
            b.Property<Guid?>("CreatorId").HasColumnType("uniqueidentifier").HasColumnName("CreatorId");
            b.Property<string>("ExtraProperties").IsRequired().HasColumnType("nvarchar(max)").HasColumnName("ExtraProperties");
            b.Property<long>("Revision").IsConcurrencyToken().HasColumnType("bigint");
            b.Property<Guid?>("TenantId").HasColumnType("uniqueidentifier").HasColumnName("TenantId");
            b.Property<Guid>("TenantScopeId").HasColumnType("uniqueidentifier");
            b.HasKey("Id");
            b.HasIndex("TenantId");
            b.HasIndex("TenantScopeId", "CorrespondenceId").IsUnique();
            b.ToTable("CorrespondenceSubmissionReviewTasks", null, t =>
            {
                t.HasCheckConstraint("CK_CorrespondenceSubmissionReviewTasks_Scope", "[TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000'");
                t.HasCheckConstraint("CK_CorrespondenceSubmissionReviewTasks_Revision", "[Revision] >= 0");
            });
            b.HasOne("ResourceryPlatformWorkflow.Workflow.IncomingCorrespondences.IncomingCorrespondenceRecord", null)
                .WithMany().HasForeignKey("TenantScopeId", "CorrespondenceId")
                .HasPrincipalKey("TenantScopeId", "Id").OnDelete(DeleteBehavior.Restrict).IsRequired();
        });
    }

    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "CorrespondenceSubmissionReviewTasks",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CorrespondenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Revision = table.Column<long>(type: "bigint", nullable: false),
                ExtraProperties = table.Column<string>(type: "nvarchar(max)", nullable: false),
                ConcurrencyStamp = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                CreatorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CorrespondenceSubmissionReviewTasks", x => x.Id);
                table.CheckConstraint("CK_CorrespondenceSubmissionReviewTasks_Scope", "[TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000'");
                table.CheckConstraint("CK_CorrespondenceSubmissionReviewTasks_Revision", "[Revision] >= 0");
                table.ForeignKey("FK_CorrespondenceSubmissionReviewTasks_IncomingCorrespondenceRecords_TenantScopeId_CorrespondenceId",
                    x => new { x.TenantScopeId, x.CorrespondenceId }, "IncomingCorrespondenceRecords",
                    principalColumns: new[] { "TenantScopeId", "Id" }, onDelete: ReferentialAction.Restrict);
            });
        migrationBuilder.CreateIndex("IX_CorrespondenceSubmissionReviewTasks_TenantId", "CorrespondenceSubmissionReviewTasks", "TenantId");
        migrationBuilder.CreateIndex("IX_CorrespondenceSubmissionReviewTasks_TenantScopeId_CorrespondenceId", "CorrespondenceSubmissionReviewTasks", new[] { "TenantScopeId", "CorrespondenceId" }, unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("Dropping durable submission work items would lose audit evidence.");
}