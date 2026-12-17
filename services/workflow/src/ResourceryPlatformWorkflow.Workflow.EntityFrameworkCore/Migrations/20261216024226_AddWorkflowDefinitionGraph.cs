using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResourceryPlatformWorkflow.Workflow.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkflowDefinitionGraph : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WfDefinitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false, collation: "Latin1_General_100_BIN2"),
                    NameKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false, collation: "Latin1_General_100_BIN2"),
                    DescriptionKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true, collation: "Latin1_General_100_BIN2"),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<short>(type: "smallint", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    PublishedAt = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
                    PublishedByUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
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
                    table.PrimaryKey("PK_WfDefinitions", x => x.Id);
                    table.UniqueConstraint("AK_WfDefinitions_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.UniqueConstraint("AK_WfDefinitions_TenantScopeId_ServiceId_Id", x => new { x.TenantScopeId, x.ServiceId, x.Id });
                    table.CheckConstraint("CK_WfDefinitions_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                    table.CheckConstraint("CK_WfDefinitions_Values", "LEN(LTRIM(RTRIM([Code]))) > 0 AND [Version] > 0 AND [Status] IN (0,1)");
                    table.ForeignKey(
                        name: "FK_WfDefinitions_WfCatalogServices_TenantScopeId_ServiceId",
                        columns: x => new { x.TenantScopeId, x.ServiceId },
                        principalTable: "WfCatalogServices",
                        principalColumns: new[] { "TenantScopeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WfDefinitions_WfLocalizationResources_TenantScopeId_DescriptionKey",
                        columns: x => new { x.TenantScopeId, x.DescriptionKey },
                        principalTable: "WfLocalizationResources",
                        principalColumns: new[] { "TenantScopeId", "ResourceKey" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WfDefinitions_WfLocalizationResources_TenantScopeId_NameKey",
                        columns: x => new { x.TenantScopeId, x.NameKey },
                        principalTable: "WfLocalizationResources",
                        principalColumns: new[] { "TenantScopeId", "ResourceKey" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WfConditionSets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DefinitionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false, collation: "Latin1_General_100_BIN2"),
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
                    table.PrimaryKey("PK_WfConditionSets", x => x.Id);
                    table.UniqueConstraint("AK_WfConditionSets_TenantScopeId_DefinitionId_Id", x => new { x.TenantScopeId, x.DefinitionId, x.Id });
                    table.UniqueConstraint("AK_WfConditionSets_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.CheckConstraint("CK_WfConditionSets_Code", "LEN(LTRIM(RTRIM([Code]))) > 0");
                    table.CheckConstraint("CK_WfConditionSets_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                    table.ForeignKey(
                        name: "FK_WfConditionSets_WfDefinitions_TenantScopeId_DefinitionId",
                        columns: x => new { x.TenantScopeId, x.DefinitionId },
                        principalTable: "WfDefinitions",
                        principalColumns: new[] { "TenantScopeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WfSteps",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DefinitionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false, collation: "Latin1_General_100_BIN2"),
                    TitleKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false, collation: "Latin1_General_100_BIN2"),
                    DescriptionKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true, collation: "Latin1_General_100_BIN2"),
                    StepType = table.Column<short>(type: "smallint", nullable: false),
                    Sequence = table.Column<int>(type: "int", nullable: false),
                    IsMandatory = table.Column<bool>(type: "bit", nullable: false),
                    AllowReassignment = table.Column<bool>(type: "bit", nullable: false),
                    EstimatedDuration = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: true),
                    DurationUnit = table.Column<short>(type: "smallint", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    ParallelMode = table.Column<short>(type: "smallint", nullable: true),
                    MatchingParallelStepId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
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
                    table.PrimaryKey("PK_WfSteps", x => x.Id);
                    table.UniqueConstraint("AK_WfSteps_TenantScopeId_DefinitionId_Id", x => new { x.TenantScopeId, x.DefinitionId, x.Id });
                    table.UniqueConstraint("AK_WfSteps_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.CheckConstraint("CK_WfSteps_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                    table.CheckConstraint("CK_WfSteps_Values", "LEN(LTRIM(RTRIM([Code]))) > 0 AND [Sequence] > 0 AND [StepType] IN (0,1,2,3,4,5,6,7,8) AND ([DurationUnit] IS NULL OR [DurationUnit] IN (0,1,2,3)) AND (([EstimatedDuration] IS NULL AND [DurationUnit] IS NULL) OR ([EstimatedDuration] IS NOT NULL AND [EstimatedDuration] >= 0 AND [DurationUnit] IS NOT NULL)) AND ([ParallelMode] IS NULL OR [ParallelMode] IN (0,1)) AND ([StepType] = 7 OR ([ParallelMode] IS NULL AND [MatchingParallelStepId] IS NULL))");
                    table.ForeignKey(
                        name: "FK_WfSteps_WfDefinitions_TenantScopeId_DefinitionId",
                        columns: x => new { x.TenantScopeId, x.DefinitionId },
                        principalTable: "WfDefinitions",
                        principalColumns: new[] { "TenantScopeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WfSteps_WfLocalizationResources_TenantScopeId_DescriptionKey",
                        columns: x => new { x.TenantScopeId, x.DescriptionKey },
                        principalTable: "WfLocalizationResources",
                        principalColumns: new[] { "TenantScopeId", "ResourceKey" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WfSteps_WfLocalizationResources_TenantScopeId_TitleKey",
                        columns: x => new { x.TenantScopeId, x.TitleKey },
                        principalTable: "WfLocalizationResources",
                        principalColumns: new[] { "TenantScopeId", "ResourceKey" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WfSteps_WfSteps_TenantScopeId_DefinitionId_MatchingParallelStepId",
                        columns: x => new { x.TenantScopeId, x.DefinitionId, x.MatchingParallelStepId },
                        principalTable: "WfSteps",
                        principalColumns: new[] { "TenantScopeId", "DefinitionId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WfConditionNodes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConditionSetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ParentNodeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    NodeType = table.Column<short>(type: "smallint", nullable: false),
                    FieldCode = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true, collation: "Latin1_General_100_BIN2"),
                    Operator = table.Column<short>(type: "smallint", nullable: true),
                    ValueType = table.Column<short>(type: "smallint", nullable: true),
                    TextValue = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
                    DecimalValue = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: true),
                    BooleanValue = table.Column<bool>(type: "bit", nullable: true),
                    DateValue = table.Column<DateOnly>(type: "date", nullable: true),
                    DateTimeValue = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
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
                    table.PrimaryKey("PK_WfConditionNodes", x => x.Id);
                    table.UniqueConstraint("AK_WfConditionNodes_TenantScopeId_ConditionSetId_Id", x => new { x.TenantScopeId, x.ConditionSetId, x.Id });
                    table.UniqueConstraint("AK_WfConditionNodes_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.CheckConstraint("CK_WfConditionNodes_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                    table.CheckConstraint("CK_WfConditionNodes_Shape", "([NodeType] IN (0,1,2) AND [FieldCode] IS NULL AND [Operator] IS NULL AND [ValueType] IS NULL AND [TextValue] IS NULL AND [DecimalValue] IS NULL AND [BooleanValue] IS NULL AND [DateValue] IS NULL AND [DateTimeValue] IS NULL) OR ([NodeType] = 3 AND [FieldCode] IS NOT NULL AND LEN(LTRIM(RTRIM([FieldCode]))) > 0 AND [Operator] IS NOT NULL AND (([Operator] IN (6,7) AND [ValueType] IS NULL AND [TextValue] IS NULL AND [DecimalValue] IS NULL AND [BooleanValue] IS NULL AND [DateValue] IS NULL AND [DateTimeValue] IS NULL) OR ([Operator] IN (0,1,2,3,4,5) AND [ValueType] IS NOT NULL AND (([ValueType] IN (2,5) AND [TextValue] IS NOT NULL AND [DecimalValue] IS NULL AND [BooleanValue] IS NULL AND [DateValue] IS NULL AND [DateTimeValue] IS NULL) OR ([ValueType] = 1 AND [TextValue] IS NULL AND [DecimalValue] IS NOT NULL AND [BooleanValue] IS NULL AND [DateValue] IS NULL AND [DateTimeValue] IS NULL) OR ([ValueType] = 0 AND [TextValue] IS NULL AND [DecimalValue] IS NULL AND [BooleanValue] IS NOT NULL AND [DateValue] IS NULL AND [DateTimeValue] IS NULL) OR ([ValueType] = 3 AND [TextValue] IS NULL AND [DecimalValue] IS NULL AND [BooleanValue] IS NULL AND [DateValue] IS NOT NULL AND [DateTimeValue] IS NULL) OR ([ValueType] = 4 AND [TextValue] IS NULL AND [DecimalValue] IS NULL AND [BooleanValue] IS NULL AND [DateValue] IS NULL AND [DateTimeValue] IS NOT NULL)))))");
                    table.CheckConstraint("CK_WfConditionNodes_Values", "[SortOrder] > 0 AND [NodeType] IN (0,1,2,3) AND ([Operator] IS NULL OR [Operator] IN (0,1,2,3,4,5,6,7)) AND ([ValueType] IS NULL OR [ValueType] IN (0,1,2,3,4,5))");
                    table.ForeignKey(
                        name: "FK_WfConditionNodes_WfConditionNodes_TenantScopeId_ConditionSetId_ParentNodeId",
                        columns: x => new { x.TenantScopeId, x.ConditionSetId, x.ParentNodeId },
                        principalTable: "WfConditionNodes",
                        principalColumns: new[] { "TenantScopeId", "ConditionSetId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WfConditionNodes_WfConditionSets_TenantScopeId_ConditionSetId",
                        columns: x => new { x.TenantScopeId, x.ConditionSetId },
                        principalTable: "WfConditionSets",
                        principalColumns: new[] { "TenantScopeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WfStepRoles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DefinitionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StepId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RoleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsRequired = table.Column<bool>(type: "bit", nullable: false),
                    AssignmentMode = table.Column<short>(type: "smallint", nullable: false),
                    OrganizationScopeMode = table.Column<short>(type: "smallint", nullable: false),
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
                    table.PrimaryKey("PK_WfStepRoles", x => x.Id);
                    table.UniqueConstraint("AK_WfStepRoles_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.CheckConstraint("CK_WfStepRoles_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                    table.CheckConstraint("CK_WfStepRoles_Values", "[RoleId] <> '00000000-0000-0000-0000-000000000000' AND [AssignmentMode] IN (0,1,2,3,4) AND [OrganizationScopeMode] IN (0)");
                    table.ForeignKey(
                        name: "FK_WfStepRoles_WfSteps_TenantScopeId_DefinitionId_StepId",
                        columns: x => new { x.TenantScopeId, x.DefinitionId, x.StepId },
                        principalTable: "WfSteps",
                        principalColumns: new[] { "TenantScopeId", "DefinitionId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WfTransitions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DefinitionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false, collation: "Latin1_General_100_BIN2"),
                    FromStepId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ToStepId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TransitionNameKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true, collation: "Latin1_General_100_BIN2"),
                    ActionCode = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false, collation: "Latin1_General_100_BIN2"),
                    ConditionSetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_WfTransitions", x => x.Id);
                    table.UniqueConstraint("AK_WfTransitions_TenantScopeId_DefinitionId_Id", x => new { x.TenantScopeId, x.DefinitionId, x.Id });
                    table.UniqueConstraint("AK_WfTransitions_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.CheckConstraint("CK_WfTransitions_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                    table.CheckConstraint("CK_WfTransitions_Values", "LEN(LTRIM(RTRIM([Code]))) > 0 AND LEN(LTRIM(RTRIM([ActionCode]))) > 0 AND [Priority] > 0");
                    table.ForeignKey(
                        name: "FK_WfTransitions_WfConditionSets_TenantScopeId_DefinitionId_ConditionSetId",
                        columns: x => new { x.TenantScopeId, x.DefinitionId, x.ConditionSetId },
                        principalTable: "WfConditionSets",
                        principalColumns: new[] { "TenantScopeId", "DefinitionId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WfTransitions_WfDefinitions_TenantScopeId_DefinitionId",
                        columns: x => new { x.TenantScopeId, x.DefinitionId },
                        principalTable: "WfDefinitions",
                        principalColumns: new[] { "TenantScopeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WfTransitions_WfLocalizationResources_TenantScopeId_TransitionNameKey",
                        columns: x => new { x.TenantScopeId, x.TransitionNameKey },
                        principalTable: "WfLocalizationResources",
                        principalColumns: new[] { "TenantScopeId", "ResourceKey" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WfTransitions_WfSteps_TenantScopeId_DefinitionId_FromStepId",
                        columns: x => new { x.TenantScopeId, x.DefinitionId, x.FromStepId },
                        principalTable: "WfSteps",
                        principalColumns: new[] { "TenantScopeId", "DefinitionId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WfTransitions_WfSteps_TenantScopeId_DefinitionId_ToStepId",
                        columns: x => new { x.TenantScopeId, x.DefinitionId, x.ToStepId },
                        principalTable: "WfSteps",
                        principalColumns: new[] { "TenantScopeId", "DefinitionId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "UX_WfConditionNodes_Order",
                table: "WfConditionNodes",
                columns: new[] { "TenantScopeId", "ConditionSetId", "ParentNodeId", "SortOrder" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_WfConditionSets_Code",
                table: "WfConditionSets",
                columns: new[] { "TenantScopeId", "DefinitionId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WfDefinitions_ServiceStatus",
                table: "WfDefinitions",
                columns: new[] { "TenantScopeId", "ServiceId", "Status", "IsActive", "Code", "Version" });

            migrationBuilder.CreateIndex(
                name: "IX_WfDefinitions_TenantScopeId_DescriptionKey",
                table: "WfDefinitions",
                columns: new[] { "TenantScopeId", "DescriptionKey" });

            migrationBuilder.CreateIndex(
                name: "IX_WfDefinitions_TenantScopeId_NameKey",
                table: "WfDefinitions",
                columns: new[] { "TenantScopeId", "NameKey" });

            migrationBuilder.CreateIndex(
                name: "UX_WfDefinitions_Identity",
                table: "WfDefinitions",
                columns: new[] { "TenantScopeId", "ServiceId", "Code", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WfStepRoles_Role",
                table: "WfStepRoles",
                columns: new[] { "TenantScopeId", "RoleId", "StepId" });

            migrationBuilder.CreateIndex(
                name: "IX_WfStepRoles_TenantScopeId_DefinitionId_StepId",
                table: "WfStepRoles",
                columns: new[] { "TenantScopeId", "DefinitionId", "StepId" });

            migrationBuilder.CreateIndex(
                name: "UX_WfStepRoles_StepRole",
                table: "WfStepRoles",
                columns: new[] { "TenantScopeId", "StepId", "RoleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WfSteps_Sequence",
                table: "WfSteps",
                columns: new[] { "TenantScopeId", "DefinitionId", "Sequence" });

            migrationBuilder.CreateIndex(
                name: "IX_WfSteps_TenantScopeId_DefinitionId_MatchingParallelStepId",
                table: "WfSteps",
                columns: new[] { "TenantScopeId", "DefinitionId", "MatchingParallelStepId" });

            migrationBuilder.CreateIndex(
                name: "IX_WfSteps_TenantScopeId_DescriptionKey",
                table: "WfSteps",
                columns: new[] { "TenantScopeId", "DescriptionKey" });

            migrationBuilder.CreateIndex(
                name: "IX_WfSteps_TenantScopeId_TitleKey",
                table: "WfSteps",
                columns: new[] { "TenantScopeId", "TitleKey" });

            migrationBuilder.CreateIndex(
                name: "UX_WfSteps_Code",
                table: "WfSteps",
                columns: new[] { "TenantScopeId", "DefinitionId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WfTransitions_TenantScopeId_DefinitionId_ConditionSetId",
                table: "WfTransitions",
                columns: new[] { "TenantScopeId", "DefinitionId", "ConditionSetId" });

            migrationBuilder.CreateIndex(
                name: "IX_WfTransitions_TenantScopeId_TransitionNameKey",
                table: "WfTransitions",
                columns: new[] { "TenantScopeId", "TransitionNameKey" });

            migrationBuilder.CreateIndex(
                name: "IX_WfTransitions_ToStep",
                table: "WfTransitions",
                columns: new[] { "TenantScopeId", "DefinitionId", "ToStepId" });

            migrationBuilder.CreateIndex(
                name: "UX_WfTransitions_Code",
                table: "WfTransitions",
                columns: new[] { "TenantScopeId", "DefinitionId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_WfTransitions_Default",
                table: "WfTransitions",
                columns: new[] { "TenantScopeId", "DefinitionId", "FromStepId", "ActionCode" },
                unique: true,
                filter: "[IsDefault] = 1 AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "UX_WfTransitions_Priority",
                table: "WfTransitions",
                columns: new[] { "TenantScopeId", "DefinitionId", "FromStepId", "ActionCode", "Priority" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Graph data must not be dropped without an approved recovery plan.");
        }
    }
}
