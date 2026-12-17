using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResourceryPlatformWorkflow.Workflow.Migrations
{
    /// <inheritdoc />
    public partial class AddSlaPolicyCalendarPersistence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "SlaPolicyId",
                table: "WfSteps",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "SlaPolicyId",
                table: "WfCatalogServices",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "WfSlaCalendars",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false, collation: "Latin1_General_100_BIN2"),
                    NameKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false, collation: "Latin1_General_100_BIN2"),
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
                    table.PrimaryKey("PK_WfSlaCalendars", x => x.Id);
                    table.UniqueConstraint("AK_WfSlaCalendars_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.CheckConstraint("CK_WfSlaCalendars_Code", "LEN(LTRIM(RTRIM([Code]))) > 0");
                    table.CheckConstraint("CK_WfSlaCalendars_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                    table.ForeignKey(
                        name: "FK_WfSlaCalendars_WfLocalizationResources_TenantScopeId_NameKey",
                        columns: x => new { x.TenantScopeId, x.NameKey },
                        principalTable: "WfLocalizationResources",
                        principalColumns: new[] { "TenantScopeId", "ResourceKey" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WfSlaPolicies",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false, collation: "Latin1_General_100_BIN2"),
                    DescriptionKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false, collation: "Latin1_General_100_BIN2"),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_WfSlaPolicies", x => x.Id);
                    table.UniqueConstraint("AK_WfSlaPolicies_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.CheckConstraint("CK_WfSlaPolicies_Code", "LEN(LTRIM(RTRIM([Code]))) > 0");
                    table.CheckConstraint("CK_WfSlaPolicies_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                    table.ForeignKey(
                        name: "FK_WfSlaPolicies_WfLocalizationResources_TenantScopeId_DescriptionKey",
                        columns: x => new { x.TenantScopeId, x.DescriptionKey },
                        principalTable: "WfLocalizationResources",
                        principalColumns: new[] { "TenantScopeId", "ResourceKey" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WfSlaCalendarVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CalendarId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<short>(type: "smallint", nullable: false),
                    TimeZoneId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    PublishedAt = table.Column<DateTime>(type: "datetime2(7)", nullable: true),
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
                    table.PrimaryKey("PK_WfSlaCalendarVersions", x => x.Id);
                    table.UniqueConstraint("AK_WfSlaCalendarVersions_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.CheckConstraint("CK_WfSlaCalendarVersions_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                    table.CheckConstraint("CK_WfSlaCalendarVersions_Values", "[Version] > 0 AND [Status] IN (0,1) AND LEN(LTRIM(RTRIM([TimeZoneId]))) > 0");
                    table.ForeignKey(
                        name: "FK_WfSlaCalendarVersions_WfSlaCalendars_TenantScopeId_CalendarId",
                        columns: x => new { x.TenantScopeId, x.CalendarId },
                        principalTable: "WfSlaCalendars",
                        principalColumns: new[] { "TenantScopeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WfSlaCalendarExceptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CalendarVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LocalDate = table.Column<DateOnly>(type: "date", nullable: false),
                    IsClosed = table.Column<bool>(type: "bit", nullable: false),
                    StartLocal = table.Column<TimeOnly>(type: "time(7)", nullable: true),
                    EndLocal = table.Column<TimeOnly>(type: "time(7)", nullable: true),
                    DescriptionKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true, collation: "Latin1_General_100_BIN2"),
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
                    table.PrimaryKey("PK_WfSlaCalendarExceptions", x => x.Id);
                    table.UniqueConstraint("AK_WfSlaCalendarExceptions_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.CheckConstraint("CK_WfSlaCalendarExceptions_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                    table.CheckConstraint("CK_WfSlaCalendarExceptions_Values", "([IsClosed] = 1 AND [StartLocal] IS NULL AND [EndLocal] IS NULL) OR ([IsClosed] = 0 AND [StartLocal] IS NOT NULL AND [EndLocal] IS NOT NULL AND [StartLocal] < [EndLocal])");
                    table.ForeignKey(
                        name: "FK_WfSlaCalendarExceptions_WfLocalizationResources_TenantScopeId_DescriptionKey",
                        columns: x => new { x.TenantScopeId, x.DescriptionKey },
                        principalTable: "WfLocalizationResources",
                        principalColumns: new[] { "TenantScopeId", "ResourceKey" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WfSlaCalendarExceptions_WfSlaCalendarVersions_TenantScopeId_CalendarVersionId",
                        columns: x => new { x.TenantScopeId, x.CalendarVersionId },
                        principalTable: "WfSlaCalendarVersions",
                        principalColumns: new[] { "TenantScopeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WfSlaCalendarWindows",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CalendarVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DayOfWeek = table.Column<short>(type: "smallint", nullable: false),
                    StartLocal = table.Column<TimeOnly>(type: "time(7)", nullable: false),
                    EndLocal = table.Column<TimeOnly>(type: "time(7)", nullable: false),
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
                    table.PrimaryKey("PK_WfSlaCalendarWindows", x => x.Id);
                    table.UniqueConstraint("AK_WfSlaCalendarWindows_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.CheckConstraint("CK_WfSlaCalendarWindows_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                    table.CheckConstraint("CK_WfSlaCalendarWindows_Values", "[DayOfWeek] IN (0,1,2,3,4,5,6) AND [StartLocal] < [EndLocal]");
                    table.ForeignKey(
                        name: "FK_WfSlaCalendarWindows_WfSlaCalendarVersions_TenantScopeId_CalendarVersionId",
                        columns: x => new { x.TenantScopeId, x.CalendarVersionId },
                        principalTable: "WfSlaCalendarVersions",
                        principalColumns: new[] { "TenantScopeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WfSlaPolicyVersions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PolicyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<short>(type: "smallint", nullable: false),
                    CalendarVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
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
                    table.PrimaryKey("PK_WfSlaPolicyVersions", x => x.Id);
                    table.UniqueConstraint("AK_WfSlaPolicyVersions_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.CheckConstraint("CK_WfSlaPolicyVersions_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                    table.CheckConstraint("CK_WfSlaPolicyVersions_Values", "[Version] > 0 AND [Status] IN (0,1)");
                    table.ForeignKey(
                        name: "FK_WfSlaPolicyVersions_WfSlaCalendarVersions_TenantScopeId_CalendarVersionId",
                        columns: x => new { x.TenantScopeId, x.CalendarVersionId },
                        principalTable: "WfSlaCalendarVersions",
                        principalColumns: new[] { "TenantScopeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WfSlaPolicyVersions_WfSlaPolicies_TenantScopeId_PolicyId",
                        columns: x => new { x.TenantScopeId, x.PolicyId },
                        principalTable: "WfSlaPolicies",
                        principalColumns: new[] { "TenantScopeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WfSlaRules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PolicyVersionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false, collation: "Latin1_General_100_BIN2"),
                    DescriptionKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    Scope = table.Column<short>(type: "smallint", nullable: false),
                    AnchorEventCode = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Direction = table.Column<short>(type: "smallint", nullable: false),
                    Duration = table.Column<decimal>(type: "decimal(19,4)", precision: 19, scale: 4, nullable: true),
                    DurationUnit = table.Column<short>(type: "smallint", nullable: true),
                    AllowPause = table.Column<bool>(type: "bit", nullable: false),
                    IsManual = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_WfSlaRules", x => x.Id);
                    table.UniqueConstraint("AK_WfSlaRules_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.UniqueConstraint("AK_WfSlaRules_TenantScopeId_PolicyVersionId_Id", x => new { x.TenantScopeId, x.PolicyVersionId, x.Id });
                    table.CheckConstraint("CK_WfSlaRules_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                    table.CheckConstraint("CK_WfSlaRules_Values", "LEN(LTRIM(RTRIM([Code]))) > 0 AND LEN(LTRIM(RTRIM([AnchorEventCode]))) > 0 AND [Scope] IN (0,1) AND [Direction] IN (0,1) AND ([DurationUnit] IS NULL OR [DurationUnit] IN (0,1,2,3)) AND (([IsManual] = 1 AND [Duration] IS NULL AND [DurationUnit] IS NULL) OR ([IsManual] = 0 AND [Duration] IS NOT NULL AND [Duration] >= 0 AND [DurationUnit] IS NOT NULL))");
                    table.ForeignKey(
                        name: "FK_WfSlaRules_WfLocalizationResources_TenantScopeId_DescriptionKey",
                        columns: x => new { x.TenantScopeId, x.DescriptionKey },
                        principalTable: "WfLocalizationResources",
                        principalColumns: new[] { "TenantScopeId", "ResourceKey" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WfSlaRules_WfSlaPolicyVersions_TenantScopeId_PolicyVersionId",
                        columns: x => new { x.TenantScopeId, x.PolicyVersionId },
                        principalTable: "WfSlaPolicyVersions",
                        principalColumns: new[] { "TenantScopeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WfSteps_TenantScopeId_SlaPolicyId",
                table: "WfSteps",
                columns: new[] { "TenantScopeId", "SlaPolicyId" });

            migrationBuilder.CreateIndex(
                name: "IX_WfCatalogServices_TenantScopeId_SlaPolicyId",
                table: "WfCatalogServices",
                columns: new[] { "TenantScopeId", "SlaPolicyId" });

            migrationBuilder.CreateIndex(
                name: "IX_WfSlaCalendarExceptions_TenantScopeId_CalendarVersionId_LocalDate_StartLocal",
                table: "WfSlaCalendarExceptions",
                columns: new[] { "TenantScopeId", "CalendarVersionId", "LocalDate", "StartLocal" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WfSlaCalendarExceptions_TenantScopeId_DescriptionKey",
                table: "WfSlaCalendarExceptions",
                columns: new[] { "TenantScopeId", "DescriptionKey" });

            migrationBuilder.CreateIndex(
                name: "IX_WfSlaCalendars_TenantScopeId_Code",
                table: "WfSlaCalendars",
                columns: new[] { "TenantScopeId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WfSlaCalendars_TenantScopeId_NameKey",
                table: "WfSlaCalendars",
                columns: new[] { "TenantScopeId", "NameKey" });

            migrationBuilder.CreateIndex(
                name: "IX_WfSlaCalendarVersions_TenantScopeId_CalendarId_Version",
                table: "WfSlaCalendarVersions",
                columns: new[] { "TenantScopeId", "CalendarId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WfSlaCalendarWindows_TenantScopeId_CalendarVersionId_DayOfWeek_StartLocal",
                table: "WfSlaCalendarWindows",
                columns: new[] { "TenantScopeId", "CalendarVersionId", "DayOfWeek", "StartLocal" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WfSlaPolicies_TenantScopeId_Code",
                table: "WfSlaPolicies",
                columns: new[] { "TenantScopeId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WfSlaPolicies_TenantScopeId_DescriptionKey",
                table: "WfSlaPolicies",
                columns: new[] { "TenantScopeId", "DescriptionKey" });

            migrationBuilder.CreateIndex(
                name: "IX_WfSlaPolicyVersions_TenantScopeId_CalendarVersionId",
                table: "WfSlaPolicyVersions",
                columns: new[] { "TenantScopeId", "CalendarVersionId" });

            migrationBuilder.CreateIndex(
                name: "IX_WfSlaPolicyVersions_TenantScopeId_PolicyId_Version",
                table: "WfSlaPolicyVersions",
                columns: new[] { "TenantScopeId", "PolicyId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WfSlaRules_TenantScopeId_DescriptionKey",
                table: "WfSlaRules",
                columns: new[] { "TenantScopeId", "DescriptionKey" });

            migrationBuilder.CreateIndex(
                name: "IX_WfSlaRules_TenantScopeId_PolicyVersionId_Code",
                table: "WfSlaRules",
                columns: new[] { "TenantScopeId", "PolicyVersionId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WfSlaRules_TenantScopeId_PolicyVersionId_Priority",
                table: "WfSlaRules",
                columns: new[] { "TenantScopeId", "PolicyVersionId", "Priority" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_WfSlaRules_Default",
                table: "WfSlaRules",
                columns: new[] { "TenantScopeId", "PolicyVersionId" },
                unique: true,
                filter: "[IsDefault] = 1 AND [IsDeleted] = 0");

            migrationBuilder.AddForeignKey(
                name: "FK_WfCatalogServices_WfSlaPolicies_TenantScopeId_SlaPolicyId",
                table: "WfCatalogServices",
                columns: new[] { "TenantScopeId", "SlaPolicyId" },
                principalTable: "WfSlaPolicies",
                principalColumns: new[] { "TenantScopeId", "Id" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_WfSteps_WfSlaPolicies_TenantScopeId_SlaPolicyId",
                table: "WfSteps",
                columns: new[] { "TenantScopeId", "SlaPolicyId" },
                principalTable: "WfSlaPolicies",
                principalColumns: new[] { "TenantScopeId", "Id" },
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("SLA data must not be destroyed by automatic rollback.");
        }
    }
}
