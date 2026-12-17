using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResourceryPlatformWorkflow.Workflow.Migrations
{
    /// <inheritdoc />
    public partial class AddCatalogueFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WfLocalizationResources",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResourceKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false, collation: "Latin1_General_100_BIN2"),
                    ResourceKind = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    IsLocked = table.Column<bool>(type: "bit", nullable: false),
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
                    table.PrimaryKey("PK_WfLocalizationResources", x => x.Id);
                    table.UniqueConstraint("AK_WfLocalizationResources_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.UniqueConstraint("AK_WfLocalizationResources_TenantScopeId_ResourceKey", x => new { x.TenantScopeId, x.ResourceKey });
                    table.CheckConstraint("CK_WfLocalizationResources_Key", "LEN(LTRIM(RTRIM([ResourceKey]))) > 0 AND LEN(LTRIM(RTRIM([ResourceKind]))) > 0");
                    table.CheckConstraint("CK_WfLocalizationResources_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                });

            migrationBuilder.CreateTable(
                name: "WfSourceDocuments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DocumentName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    ContentHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    DocumentVersion = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    StorageReference = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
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
                    table.PrimaryKey("PK_WfSourceDocuments", x => x.Id);
                    table.UniqueConstraint("AK_WfSourceDocuments_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.CheckConstraint("CK_WfSourceDocuments_Name", "LEN(LTRIM(RTRIM([DocumentName]))) > 0");
                    table.CheckConstraint("CK_WfSourceDocuments_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                });

            migrationBuilder.CreateTable(
                name: "WfCatalogServices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false, collation: "Latin1_General_100_BIN2"),
                    TitleKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false, collation: "Latin1_General_100_BIN2"),
                    ActivitiesKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false, collation: "Latin1_General_100_BIN2"),
                    OrganizationUnitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DisplayOrder = table.Column<int>(type: "int", nullable: false),
                    LegacyServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true),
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
                    table.PrimaryKey("PK_WfCatalogServices", x => x.Id);
                    table.UniqueConstraint("AK_WfCatalogServices_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.CheckConstraint("CK_WfCatalogServices_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                    table.CheckConstraint("CK_WfCatalogServices_Values", "LEN(LTRIM(RTRIM([Code]))) > 0 AND [DisplayOrder] > 0 AND [OrganizationUnitId] <> '00000000-0000-0000-0000-000000000000'");
                    table.ForeignKey(
                        name: "FK_WfCatalogServices_WfLocalizationResources_TenantScopeId_ActivitiesKey",
                        columns: x => new { x.TenantScopeId, x.ActivitiesKey },
                        principalTable: "WfLocalizationResources",
                        principalColumns: new[] { "TenantScopeId", "ResourceKey" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WfCatalogServices_WfLocalizationResources_TenantScopeId_TitleKey",
                        columns: x => new { x.TenantScopeId, x.TitleKey },
                        principalTable: "WfLocalizationResources",
                        principalColumns: new[] { "TenantScopeId", "ResourceKey" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WfLocalizationEntries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResourceKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Culture = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Value = table.Column<string>(type: "nvarchar(max)", nullable: false),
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
                    table.PrimaryKey("PK_WfLocalizationEntries", x => x.Id);
                    table.UniqueConstraint("AK_WfLocalizationEntries_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.CheckConstraint("CK_WfLocalizationEntries_Culture", "[Culture] IN ('en','fr','pt')");
                    table.CheckConstraint("CK_WfLocalizationEntries_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                    table.ForeignKey(
                        name: "FK_WfLocalizationEntries_WfLocalizationResources_TenantScopeId_ResourceKey",
                        columns: x => new { x.TenantScopeId, x.ResourceKey },
                        principalTable: "WfLocalizationResources",
                        principalColumns: new[] { "TenantScopeId", "ResourceKey" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WfSourceReferences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceDocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PageStart = table.Column<int>(type: "int", nullable: true),
                    PageEnd = table.Column<int>(type: "int", nullable: true),
                    Section = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    ValidationStatus = table.Column<short>(type: "smallint", nullable: false),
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
                    table.PrimaryKey("PK_WfSourceReferences", x => x.Id);
                    table.UniqueConstraint("AK_WfSourceReferences_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.CheckConstraint("CK_WfSourceReferences_Pages", "([PageStart] IS NULL OR [PageStart] >= 1) AND ([PageEnd] IS NULL OR ([PageStart] IS NOT NULL AND [PageEnd] >= [PageStart]))");
                    table.CheckConstraint("CK_WfSourceReferences_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                    table.CheckConstraint("CK_WfSourceReferences_Status", "[ValidationStatus] IN (0,1,2)");
                    table.ForeignKey(
                        name: "FK_WfSourceReferences_WfSourceDocuments_TenantScopeId_SourceDocumentId",
                        columns: x => new { x.TenantScopeId, x.SourceDocumentId },
                        principalTable: "WfSourceDocuments",
                        principalColumns: new[] { "TenantScopeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WfServiceDetails",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LocalizationKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false, collation: "Latin1_General_100_BIN2"),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_WfServiceDetails", x => x.Id);
                    table.UniqueConstraint("AK_WfServiceDetails_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.CheckConstraint("CK_WfServiceDetails_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                    table.CheckConstraint("CK_WfServiceDetails_SortOrder", "[SortOrder] > 0");
                    table.ForeignKey(
                        name: "FK_WfServiceDetails_WfCatalogServices_TenantScopeId_ServiceId",
                        columns: x => new { x.TenantScopeId, x.ServiceId },
                        principalTable: "WfCatalogServices",
                        principalColumns: new[] { "TenantScopeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WfServiceDetails_WfLocalizationResources_TenantScopeId_LocalizationKey",
                        columns: x => new { x.TenantScopeId, x.LocalizationKey },
                        principalTable: "WfLocalizationResources",
                        principalColumns: new[] { "TenantScopeId", "ResourceKey" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WfServiceOutcomes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LocalizationKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false, collation: "Latin1_General_100_BIN2"),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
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
                    table.PrimaryKey("PK_WfServiceOutcomes", x => x.Id);
                    table.UniqueConstraint("AK_WfServiceOutcomes_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.CheckConstraint("CK_WfServiceOutcomes_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                    table.CheckConstraint("CK_WfServiceOutcomes_SortOrder", "[SortOrder] > 0");
                    table.ForeignKey(
                        name: "FK_WfServiceOutcomes_WfCatalogServices_TenantScopeId_ServiceId",
                        columns: x => new { x.TenantScopeId, x.ServiceId },
                        principalTable: "WfCatalogServices",
                        principalColumns: new[] { "TenantScopeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WfServiceOutcomes_WfLocalizationResources_TenantScopeId_LocalizationKey",
                        columns: x => new { x.TenantScopeId, x.LocalizationKey },
                        principalTable: "WfLocalizationResources",
                        principalColumns: new[] { "TenantScopeId", "ResourceKey" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WfServiceSourceReferences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceReferenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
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
                    table.PrimaryKey("PK_WfServiceSourceReferences", x => x.Id);
                    table.UniqueConstraint("AK_WfServiceSourceReferences_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.CheckConstraint("CK_WfServiceSourceReferences_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                    table.ForeignKey(
                        name: "FK_WfServiceSourceReferences_WfCatalogServices_TenantScopeId_ServiceId",
                        columns: x => new { x.TenantScopeId, x.ServiceId },
                        principalTable: "WfCatalogServices",
                        principalColumns: new[] { "TenantScopeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WfServiceSourceReferences_WfSourceReferences_TenantScopeId_SourceReferenceId",
                        columns: x => new { x.TenantScopeId, x.SourceReferenceId },
                        principalTable: "WfSourceReferences",
                        principalColumns: new[] { "TenantScopeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WfDetailSourceReferences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DetailId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceReferenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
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
                    table.PrimaryKey("PK_WfDetailSourceReferences", x => x.Id);
                    table.UniqueConstraint("AK_WfDetailSourceReferences_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.CheckConstraint("CK_WfDetailSourceReferences_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                    table.ForeignKey(
                        name: "FK_WfDetailSourceReferences_WfServiceDetails_TenantScopeId_DetailId",
                        columns: x => new { x.TenantScopeId, x.DetailId },
                        principalTable: "WfServiceDetails",
                        principalColumns: new[] { "TenantScopeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WfDetailSourceReferences_WfSourceReferences_TenantScopeId_SourceReferenceId",
                        columns: x => new { x.TenantScopeId, x.SourceReferenceId },
                        principalTable: "WfSourceReferences",
                        principalColumns: new[] { "TenantScopeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "WfOutcomeSourceReferences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TenantScopeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OutcomeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SourceReferenceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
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
                    table.PrimaryKey("PK_WfOutcomeSourceReferences", x => x.Id);
                    table.UniqueConstraint("AK_WfOutcomeSourceReferences_TenantScopeId_Id", x => new { x.TenantScopeId, x.Id });
                    table.CheckConstraint("CK_WfOutcomeSourceReferences_Scope", "([TenantId] IS NULL AND [TenantScopeId] = '00000000-0000-0000-0000-000000000000') OR ([TenantId] IS NOT NULL AND [TenantId] = [TenantScopeId] AND [TenantId] <> '00000000-0000-0000-0000-000000000000')");
                    table.ForeignKey(
                        name: "FK_WfOutcomeSourceReferences_WfServiceOutcomes_TenantScopeId_OutcomeId",
                        columns: x => new { x.TenantScopeId, x.OutcomeId },
                        principalTable: "WfServiceOutcomes",
                        principalColumns: new[] { "TenantScopeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_WfOutcomeSourceReferences_WfSourceReferences_TenantScopeId_SourceReferenceId",
                        columns: x => new { x.TenantScopeId, x.SourceReferenceId },
                        principalTable: "WfSourceReferences",
                        principalColumns: new[] { "TenantScopeId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WfCatalogServices_TenantScopeId_ActivitiesKey",
                table: "WfCatalogServices",
                columns: new[] { "TenantScopeId", "ActivitiesKey" });

            migrationBuilder.CreateIndex(
                name: "IX_WfCatalogServices_TenantScopeId_Code",
                table: "WfCatalogServices",
                columns: new[] { "TenantScopeId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WfCatalogServices_TenantScopeId_LegacyServiceId",
                table: "WfCatalogServices",
                columns: new[] { "TenantScopeId", "LegacyServiceId" },
                unique: true,
                filter: "[LegacyServiceId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_WfCatalogServices_TenantScopeId_OrganizationUnitId_IsActive_DisplayOrder_Code",
                table: "WfCatalogServices",
                columns: new[] { "TenantScopeId", "OrganizationUnitId", "IsActive", "DisplayOrder", "Code" });

            migrationBuilder.CreateIndex(
                name: "IX_WfCatalogServices_TenantScopeId_TitleKey",
                table: "WfCatalogServices",
                columns: new[] { "TenantScopeId", "TitleKey" });

            migrationBuilder.CreateIndex(
                name: "IX_WfDetailSourceReferences_TenantScopeId_DetailId_SourceReferenceId",
                table: "WfDetailSourceReferences",
                columns: new[] { "TenantScopeId", "DetailId", "SourceReferenceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WfDetailSourceReferences_TenantScopeId_SourceReferenceId",
                table: "WfDetailSourceReferences",
                columns: new[] { "TenantScopeId", "SourceReferenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_WfLocalizationEntries_TenantScopeId_Culture_ResourceKey",
                table: "WfLocalizationEntries",
                columns: new[] { "TenantScopeId", "Culture", "ResourceKey" });

            migrationBuilder.CreateIndex(
                name: "IX_WfLocalizationEntries_TenantScopeId_ResourceKey_Culture",
                table: "WfLocalizationEntries",
                columns: new[] { "TenantScopeId", "ResourceKey", "Culture" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WfOutcomeSourceReferences_TenantScopeId_OutcomeId_SourceReferenceId",
                table: "WfOutcomeSourceReferences",
                columns: new[] { "TenantScopeId", "OutcomeId", "SourceReferenceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WfOutcomeSourceReferences_TenantScopeId_SourceReferenceId",
                table: "WfOutcomeSourceReferences",
                columns: new[] { "TenantScopeId", "SourceReferenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_WfServiceDetails_TenantScopeId_LocalizationKey",
                table: "WfServiceDetails",
                columns: new[] { "TenantScopeId", "LocalizationKey" });

            migrationBuilder.CreateIndex(
                name: "IX_WfServiceDetails_TenantScopeId_ServiceId_LocalizationKey",
                table: "WfServiceDetails",
                columns: new[] { "TenantScopeId", "ServiceId", "LocalizationKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WfServiceDetails_TenantScopeId_ServiceId_SortOrder",
                table: "WfServiceDetails",
                columns: new[] { "TenantScopeId", "ServiceId", "SortOrder" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WfServiceOutcomes_TenantScopeId_LocalizationKey",
                table: "WfServiceOutcomes",
                columns: new[] { "TenantScopeId", "LocalizationKey" });

            migrationBuilder.CreateIndex(
                name: "IX_WfServiceOutcomes_TenantScopeId_ServiceId_LocalizationKey",
                table: "WfServiceOutcomes",
                columns: new[] { "TenantScopeId", "ServiceId", "LocalizationKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WfServiceOutcomes_TenantScopeId_ServiceId_SortOrder",
                table: "WfServiceOutcomes",
                columns: new[] { "TenantScopeId", "ServiceId", "SortOrder" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WfServiceSourceReferences_TenantScopeId_ServiceId_SourceReferenceId",
                table: "WfServiceSourceReferences",
                columns: new[] { "TenantScopeId", "ServiceId", "SourceReferenceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WfServiceSourceReferences_TenantScopeId_SourceReferenceId",
                table: "WfServiceSourceReferences",
                columns: new[] { "TenantScopeId", "SourceReferenceId" });

            migrationBuilder.CreateIndex(
                name: "IX_WfSourceReferences_TenantScopeId_SourceDocumentId_PageStart",
                table: "WfSourceReferences",
                columns: new[] { "TenantScopeId", "SourceDocumentId", "PageStart" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new System.NotSupportedException("Catalogue data must not be deleted without an approved recovery plan.");
        }
    }
}
