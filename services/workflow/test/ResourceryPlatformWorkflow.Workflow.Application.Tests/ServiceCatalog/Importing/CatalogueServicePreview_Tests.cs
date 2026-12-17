using System;
using System.IO;
using System.Security.Cryptography;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using ResourceryPlatformWorkflow.Workflow.CatalogueImportStaging;
using Volo.Abp;
using Xunit;

namespace ResourceryPlatformWorkflow.Workflow.ServiceCatalog.Importing.Tests;

public class CatalogueServicePreview_Tests
{
    [Fact]
    public void Preview_retains_source_order_values_and_row_issues_without_deduplicating()
    {
        var batch = Batch(Workbook());
        var page = CatalogueImportStagingAppService.BuildServicePreview(batch, 0, 1);
        Assert.Equal(2, page.TotalCount);
        var first = Assert.Single(page.Items);
        Assert.Equal(2, first.SourceRow);
        Assert.Equal(" S1 ", first.ServiceCode);
        Assert.Equal("Source title", first.Title);
        Assert.Equal("Division label, not an ID", first.DivisionOrOffice);
        Assert.Equal("document.pdf", first.SourceDocument);
        Assert.Equal("4-5", first.SourcePage);
        Assert.Equal(1, first.OutcomeCount);
        Assert.Equal(1, first.DetailCount);
        Assert.Contains(first.RowIssues, issue => issue.Code == "RelationshipMismatch");
        var second = Assert.Single(CatalogueImportStagingAppService.BuildServicePreview(batch, 1, 1).Items);
        Assert.Equal(3, second.SourceRow);
        Assert.Contains(second.RowIssues, issue => issue.Code == "DuplicateKey");
        Assert.Empty(CatalogueImportStagingAppService.BuildServicePreview(batch, 2, 1).Items);
    }

    [Fact]
    public void Preview_rejects_bad_pages_stale_versions_and_corrupt_content()
    {
        var bytes = Workbook();
        var batch = Batch(bytes);
        Assert.Throws<UserFriendlyException>(() => CatalogueImportStagingAppService.BuildServicePreview(batch, -1, 1));
        Assert.Throws<UserFriendlyException>(() => CatalogueImportStagingAppService.BuildServicePreview(batch, 0, 0));
        Assert.Throws<UserFriendlyException>(() => CatalogueImportStagingAppService.BuildServicePreview(batch, 0, 101));
        var old = new CatalogueImportBatch(Guid.NewGuid(), null, batch.FileHash, 1, bytes, "[]", 0);
        Assert.Contains("unsupported staging version", Assert.Throws<UserFriendlyException>(() => CatalogueImportStagingAppService.BuildServicePreview(old, 0, 1)).Message);
        var corrupt = new CatalogueImportBatch(Guid.NewGuid(), null, "wrong hash", CatalogueImportLimits.SchemaVersion, bytes, "[]", 0);
        Assert.Contains("integrity check", Assert.Throws<UserFriendlyException>(() => CatalogueImportStagingAppService.BuildServicePreview(corrupt, 0, 1)).Message);
        Assert.Throws<UserFriendlyException>(() => CatalogueImportStagingAppService.BuildServicePreview(Batch(new byte[] { 1, 2, 3 }), 0, 1));
    }

    [Fact]
    public void Supplied_workbook_has_a_bounded_review_preview()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "serviceworkflows", "DCP_Service_Workflow_Seed_Data.xlsx")))
            directory = directory.Parent;
        Assert.NotNull(directory);
        var bytes = File.ReadAllBytes(Path.Combine(directory!.FullName, "serviceworkflows", "DCP_Service_Workflow_Seed_Data.xlsx"));
        var page = CatalogueImportStagingAppService.BuildServicePreview(Batch(bytes), 0, 10);
        Assert.Equal(47, page.TotalCount);
        Assert.Equal(10, page.Items.Count);
        Assert.Equal(8, page.Items[0].DetailCount);
    }

    private static CatalogueImportBatch Batch(byte[] content) => new(Guid.NewGuid(), null,
        Convert.ToHexString(SHA256.HashData(content)), CatalogueImportLimits.SchemaVersion, content, "[]", 0);

    private static byte[] Workbook()
    {
        using var stream = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook, true))
        {
            var book = document.AddWorkbookPart();
            book.Workbook = new Workbook(new Sheets());
            AddSheet("Services", 1, new SheetData(
                new Row(Cell("A1", "ServiceCode"), Cell("B1", "Title"), Cell("C1", "DivisionOrOffice"), Cell("D1", "SourceDocument"), Cell("E1", "SourcePage")) { RowIndex = 1 },
                new Row(Cell("A2", " S1 "), Cell("B2", "Source title"), Cell("C2", "Division label, not an ID"), Cell("D2", "document.pdf"), Cell("E2", "4-5")) { RowIndex = 2 },
                new Row(Cell("A3", "s1")) { RowIndex = 3 }));
            AddSheet("ServiceOutcomes", 2, ChildRows());
            AddSheet("ServiceDetails", 3, ChildRows());

            void AddSheet(string name, uint id, SheetData rows)
            {
                var part = book.AddNewPart<WorksheetPart>();
                part.Worksheet = new Worksheet(rows);
                book.Workbook.Sheets!.Append(new Sheet { Name = name, SheetId = id, Id = book.GetIdOfPart(part) });
            }
        }
        return stream.ToArray();
    }

    private static SheetData ChildRows() => new(
        new Row(Cell("A1", "ServiceCode"), Cell("B1", "SortOrder"), Cell("C1", "LocalizationKey")) { RowIndex = 1 },
        new Row(Cell("A2", "S1"), Cell("B2", "1"), Cell("C2", "key")) { RowIndex = 2 });

    private static Cell Cell(string reference, string value) => new()
    {
        CellReference = reference,
        DataType = CellValues.InlineString,
        InlineString = new InlineString(new Text(value) { Space = SpaceProcessingModeValues.Preserve })
    };
}