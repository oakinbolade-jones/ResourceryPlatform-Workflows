#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using ResourceryPlatformWorkflow.Workflow.ServiceCatalog.Importing;
using Xunit;

namespace ResourceryPlatformWorkflow.Workflow.ServiceCatalog.Importing.Tests;

public class WorkbookReader_Tests
{
    [Fact]
    public void Reads_supplied_workbook_without_inventing_translations_or_steps()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "serviceworkflows", "DCP_Service_Workflow_Seed_Data.xlsx")))
            directory = directory.Parent;
        Assert.NotNull(directory);
        using var stream = File.OpenRead(Path.Combine(directory!.FullName, "serviceworkflows", "DCP_Service_Workflow_Seed_Data.xlsx"));
        var result = new WorkbookReader().Read(stream);
        Assert.True(result.HasErrors);
        Assert.Contains(result.Issues, i => i.Code == "DuplicateKey" && i.Sheet == "WorkflowSteps");
        Assert.Contains(result.Issues, i => i.Code == "DuplicateKey" && i.Sheet == "StepRoles");
        Assert.Equal(47, result.Services.Count);
        Assert.Equal(6, result.Rows("SLA_Rules1").Count);
        Assert.Contains(result.Issues, i => i.Code == "EmptySlaRules");
        Assert.All(result.Rows("Localizations"), x => Assert.Equal("en", x.Key("Culture")));
        Assert.Contains(result.Services, x => !result.Rows("WorkflowSteps").Any(s => s.Key("ServiceCode") == x.Service.Key("ServiceCode")));
        Assert.Equal(8, result.Services[0].Details.Count);
        Assert.Equal("Workflow_Directors_office_220426(1).pdf", result.Services[0].Service["SourceDocument"]);
        Assert.Equal("4", result.Services[0].Service["SourcePage"]);
        Assert.True(stream.CanRead);
    }

    [Fact]
    public void Maps_sparse_reordered_headers_and_shared_inline_numeric_cells()
    {
        using var stream = Workbook(new[]
        {
            ("Services", new[] { Row(1, Inline("C1", "Title"), Inline("A1", "ServiceCode"), Inline("E1", "SourcePage")), Row(4, Shared("C4", 0), Inline("A4", " S1 "), Number("E4", "4")) }),
            ("StepRoles", new[] { Row(1, Inline("A1", "ServiceCode"), Inline("B1", "StepNumber"), Inline("C1", "RoleName"), Inline("D1", "AssignmentMode"), Inline("E1", "IsRequired")), Row(5, Inline("A5", "S1"), Number("B5", "1.0"), Inline("C5", "role"), Inline("D5", "manual"), Number("E5", "1")) })
        }, " Full value ");
        var result = new WorkbookReader().Read(stream);
        var service = Assert.Single(result.Rows("Services"));
        Assert.Equal(" Full value ", service["Title"]);
        Assert.Equal(" S1 ", service["ServiceCode"]);
        Assert.Equal("4", service["SourcePage"]);
        Assert.Equal((uint)4, service.RowNumber);
        Assert.Equal(1, Assert.Single(result.Rows("StepRoles")).Integer("StepNumber"));
        Assert.Contains(result.Issues, i => i.Code == "MissingHeader" && i.Column == "Activities");
        Assert.Contains(result.Issues, i => i.Code == "UnknownStep" && i.Row == 5);
    }

    [Fact]
    public void Reports_duplicate_keys_bad_references_invalid_values_and_relationship_mismatches()
    {
        using var stream = Workbook(new[]
        {
            ("Services", new[] { Headers("ServiceCode", "TitleKey", "OutcomeKeys"), Data("S1", "missing", "O1"), Data("s1", "missing", "O1") }),
            ("ServiceOutcomes", new[] { Headers("ServiceCode", "SortOrder", "LocalizationKey"), Data("S1", "1", "O2"), Data("S1", "1.0", "O2"), Data("unknown", "oops", "missing") }),
            ("StepRoles", new[] { Headers("ServiceCode", "StepNumber", "RoleName", "AssignmentMode", "IsRequired"), Data("S1", "1", "Actor", "manual", "yes"), Data("s1", "1.0", "actor", "manual", "1") }),
            ("Localizations", new[] { Headers("ResourceKey", "Culture", "Value"), Data("O2", "fr", "bonjour"), Data("O2", "FR", "autre") })
        });
        var result = new WorkbookReader().Read(stream);
        foreach (var code in new[] { "DuplicateKey", "UnknownService", "UnknownRole", "UnknownStep", "InvalidBoolean", "InvalidInteger", "UnknownLocalizationKey", "MissingEnglishLocalization", "RelationshipMismatch" })
            Assert.Contains(result.Issues, i => i.Code == code);
        Assert.Equal(2, result.Services[0].Outcomes.Count);
    }

    [Fact]
    public void Preserves_physical_rows_and_unmapped_cells()
    {
        using var stream = Workbook(new[]
        {
            ("Services", new[] { Row(1, Inline("A1", "ServiceCode")),
                Row(2, Inline("A2", "S1"), Inline("C2", "unmapped")),
                Row(3, Inline("A3", "S1")), Row(4) })
        });
        var result = new WorkbookReader().Read(stream);
        Assert.Equal(4, result.RawRows.Count);
        Assert.Equal("unmapped", result.RawRows[1].Cells[1].Value);
        Assert.Empty(result.RawRows[3].Cells);
        Assert.Equal(2, result.Rows("Services").Count);
        Assert.Contains(result.Issues, i => i.Code == "DuplicateKey");
    }

    [Fact]
    public void Invalid_workbook_is_reported_without_closing_stream()
    {
        using var stream = new MemoryStream(new byte[] { 1, 2, 3 });
        var result = new WorkbookReader().Read(stream);
        Assert.Contains(result.Issues, i => i.Code == "InvalidWorkbook");
        Assert.True(stream.CanRead);
    }

    private static Row Headers(params string[] values) => MakeRow(1, values);
    private static Row Data(params string[] values) => MakeRow(0, values);
    private static Row MakeRow(uint number, string[] values) => Row(number, values.Select((v, i) => Inline($"{(char)('A' + i)}{(number == 0 ? 2 : number)}", v)).ToArray());
    private static Row Row(uint number, params Cell[] cells) => number == 0 ? new Row(cells) : new Row(cells) { RowIndex = number };
    private static Cell Inline(string reference, string value) => new() { CellReference = reference, DataType = CellValues.InlineString, InlineString = new InlineString(new Text(value) { Space = SpaceProcessingModeValues.Preserve }) };
    private static Cell Shared(string reference, int value) => new() { CellReference = reference, DataType = CellValues.SharedString, CellValue = new CellValue(value.ToString()) };
    private static Cell Number(string reference, string value) => new() { CellReference = reference, CellValue = new CellValue(value) };

    private static MemoryStream Workbook(IEnumerable<(string Name, Row[] Rows)> sheets, string shared = "shared")
    {
        var stream = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook, true))
        {
            var book = document.AddWorkbookPart();
            book.Workbook = new Workbook(new Sheets());
            book.AddNewPart<SharedStringTablePart>().SharedStringTable = new SharedStringTable(new SharedStringItem(new Text(shared) { Space = SpaceProcessingModeValues.Preserve }));
            uint id = 1;
            foreach (var (name, rows) in sheets)
            {
                var part = book.AddNewPart<WorksheetPart>();
                part.Worksheet = new Worksheet(new SheetData(rows));
                book.Workbook.Sheets!.Append(new Sheet { Name = name, SheetId = id++, Id = book.GetIdOfPart(part) });
            }
        }
        stream.Position = 0;
        return stream;
    }
}