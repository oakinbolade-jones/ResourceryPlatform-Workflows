#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace ResourceryPlatformWorkflow.Workflow.ServiceCatalog.Importing;

/// <summary>Reads the DCP seed workbook. The input stream is left open and read from its current position.</summary>
public sealed class WorkbookReader
{
    private static readonly StringComparer Comparer = StringComparer.OrdinalIgnoreCase;
    private static readonly Dictionary<string, string[]> Schemas = new(StringComparer.Ordinal)
    {
        ["Services"] = new[] { "ServiceCode", "Title", "Activities", "Outcome", "Details", "SLA", "DivisionOrOffice", "SourceDocument", "SourcePage", "DataStatus", "TitleKey", "ActivitiesKey", "SLAKey", "OutcomeKeys", "DetailsKeys" },
        ["ServiceOutcomes"] = new[] { "ServiceCode", "SortOrder", "LocalizationKey" },
        ["ServiceDetails"] = new[] { "ServiceCode", "SortOrder", "LocalizationKey" },
        ["WorkflowSteps"] = new[] { "ServiceCode", "StepNumber", "StepName", "Description", "Branch", "Condition", "ResponsibleRoleNames", "StepSla", "IsActive" },
        ["Roles"] = new[] { "RoleCode", "Name", "Description", "OrganizationalUnit", "IsActive", "Notes" },
        ["StepRoles"] = new[] { "ServiceCode", "StepNumber", "RoleName", "AssignmentMode", "IsRequired" },
        ["Localizations"] = new[] { "ResourceKey", "Culture", "Value", "EntityType", "EntityCode", "Field" },
        ["SLA_Rules"] = new[] { "ServiceCode", "SLAType", "Rule", "Source", "Note" },
        ["SLA_Rules1"] = new[] { "ServiceCode", "SLAType", "Rule", "Source", "Note" }
    };

    public WorkbookReadResult Read(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var issues = new List<WorkbookIssue>();
        var sheets = new Dictionary<string, IReadOnlyList<WorkbookRow>>(StringComparer.Ordinal);
        var rawRows = new List<WorkbookRawRow>();
        try
        {
            // Open XML needs a seekable stream; copying also keeps the caller's stream open.
            using var copy = new MemoryStream();
            stream.CopyTo(copy);
            copy.Position = 0;
            using var document = SpreadsheetDocument.Open(copy, false);
            var book = document.WorkbookPart ?? throw new InvalidDataException("Workbook part is missing.");
            var strings = book.SharedStringTablePart?.SharedStringTable?.Elements<SharedStringItem>().ToArray() ?? Array.Empty<SharedStringItem>();
            foreach (var sheet in book.Workbook.Sheets?.Elements<Sheet>() ?? Enumerable.Empty<Sheet>())
            {
                var name = sheet.Name?.Value ?? string.Empty;
                if (sheet.Id?.Value == null || book.GetPartById(sheet.Id.Value) is not WorksheetPart part)
                {
                    Add(issues, "InvalidSheet", "Worksheet part is missing or invalid.", name);
                    continue;
                }
                uint lastRow = 0;
                foreach (var row in part.Worksheet.GetFirstChild<SheetData>()?.Elements<Row>() ?? Enumerable.Empty<Row>())
                {
                    var number = row.RowIndex?.Value ?? checked(lastRow + 1);
                    lastRow = number;
                    var rawCells = row.Elements<Cell>().Select(cell => new WorkbookRawCell(
                        cell.CellReference?.Value, cell.DataType?.Value.ToString(),
                        Value(cell, strings, new List<WorkbookIssue>(), name, number), cell.CellFormula?.Text)).ToArray();
                    rawRows.Add(new WorkbookRawRow(name, number, rawCells));
                }
                if (sheets.ContainsKey(name))
                {
                    Add(issues, "DuplicateSheet", "Duplicate worksheet name.", name);
                    continue;
                }
                sheets[name] = ReadSheet(name, part, strings, issues);
            }
        }
        catch (Exception ex) when (ex is OpenXmlPackageException or InvalidDataException or IOException or ArgumentException or FormatException or OverflowException or System.Xml.XmlException or KeyNotFoundException)
        {
            Add(issues, "InvalidWorkbook", $"Cannot read workbook: {ex.Message}", string.Empty);
        }

        foreach (var schema in Schemas.Where(x => !x.Key.StartsWith("SLA_Rules", StringComparison.Ordinal)))
            if (!sheets.ContainsKey(schema.Key)) Add(issues, "MissingSheet", "Required worksheet is missing.", schema.Key);

        if (!sheets.TryGetValue("SLA_Rules", out var sla) || sla.Count == 0)
            Add(issues, "EmptySlaRules", "SLA_Rules is missing or empty; check SLA_Rules1 for rules.", "SLA_Rules", severity: WorkbookIssueSeverity.Warning);
        if ((!sheets.TryGetValue("SLA_Rules1", out var sla1) || sla1.Count == 0) &&
            (!sheets.TryGetValue("SLA_Rules", out sla) || sla.Count == 0))
            Add(issues, "MissingSlaRules", "No SLA rule rows were found.", "SLA_Rules1", severity: WorkbookIssueSeverity.Warning);

        var result = new WorkbookReadResult { Sheets = sheets, RawRows = rawRows };
        Validate(result, issues);
        result.Issues = issues;
        return result;
    }

    private static IReadOnlyList<WorkbookRow> ReadSheet(string name, WorksheetPart part,
        SharedStringItem[] strings, List<WorkbookIssue> issues)
    {
        var rows = part.Worksheet.GetFirstChild<SheetData>()?.Elements<Row>().ToList() ?? new List<Row>();
        var result = new List<WorkbookRow>();
        if (rows.Count == 0)
        {
            if (Schemas.ContainsKey(name) && !name.StartsWith("SLA_Rules", StringComparison.Ordinal))
                Add(issues, "MissingHeader", "Worksheet has no header row.", name);
            return result;
        }
        var headerRow = rows[0];
        var headerNumber = headerRow.RowIndex?.Value ?? 1;
        var headers = new Dictionary<int, string>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (column, cell) in Cells(headerRow))
        {
            var header = Value(cell, strings, issues, name, headerNumber);
            if (string.IsNullOrWhiteSpace(header)) continue;
            if (!names.Add(header)) Add(issues, "DuplicateHeader", $"Duplicate header '{header}'.", name, headerNumber, header);
            else headers[column] = header;
        }
        if (Schemas.TryGetValue(name, out var required))
            foreach (var header in required)
                if (!names.Contains(header)) Add(issues, "MissingHeader", $"Required header '{header}' is missing.", name, headerNumber, header);

        uint lastRow = headerNumber;
        foreach (var row in rows.Skip(1))
        {
            var rowNumber = row.RowIndex?.Value ?? lastRow + 1;
            lastRow = rowNumber;
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            var hasValue = false;
            foreach (var (column, cell) in Cells(row))
            {
                var value = Value(cell, strings, issues, name, rowNumber);
                if (!string.IsNullOrWhiteSpace(value)) hasValue = true;
                if (headers.TryGetValue(column, out var header)) values[header] = value;
                else if (!string.IsNullOrWhiteSpace(value)) Add(issues, "UnmappedCell", "Cell has no corresponding header.", name, rowNumber);
            }
            if (hasValue) result.Add(new WorkbookRow(name, rowNumber, values));
        }
        return result;
    }

    private static IEnumerable<(int Column, Cell Cell)> Cells(Row row)
    {
        var next = 0;
        foreach (var cell in row.Elements<Cell>())
        {
            var reference = cell.CellReference?.Value;
            var column = 0;
            if (!string.IsNullOrEmpty(reference))
                foreach (var ch in reference)
                {
                    var upper = char.ToUpperInvariant(ch);
                    if (upper < 'A' || upper > 'Z') break;
                    column = checked(column * 26 + upper - 'A' + 1);
                }
            var index = column > 0 ? column - 1 : next;
            next = index + 1;
            yield return (index, cell);
        }
    }

    private static string Value(Cell cell, SharedStringItem[] strings, List<WorkbookIssue> issues, string sheet, uint row)
    {
        var raw = cell.CellValue?.Text ?? string.Empty;
        if (cell.DataType?.Value == CellValues.InlineString) return cell.InlineString?.InnerText ?? string.Empty;
        if (cell.DataType?.Value == CellValues.SharedString)
        {
            if (int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out var index) && index >= 0 && index < strings.Length)
                return strings[index].InnerText;
            Add(issues, "InvalidSharedString", "Invalid shared string index.", sheet, row, cell.CellReference?.Value);
            return raw;
        }
        if (cell.DataType?.Value == CellValues.Error)
            Add(issues, "CellError", $"Excel cell contains an error: {raw}", sheet, row, cell.CellReference?.Value);
        if (cell.CellFormula != null && cell.CellValue == null)
            Add(issues, "MissingFormulaValue", "Formula has no cached value.", sheet, row, cell.CellReference?.Value);
        return raw;
    }

    private static void Validate(WorkbookReadResult result, List<WorkbookIssue> issues)
    {
        var services = result.Rows("Services");
        var outcomes = result.Rows("ServiceOutcomes");
        var details = result.Rows("ServiceDetails");
        var steps = result.Rows("WorkflowSteps");
        var stepRoles = result.Rows("StepRoles");
        var roles = result.Rows("Roles");
        var localizations = result.Rows("Localizations");
        var rules = result.Rows("SLA_Rules").Concat(result.Rows("SLA_Rules1")).ToArray();

        Required(services, issues, "ServiceCode", "Title", "Activities", "TitleKey", "ActivitiesKey");
        Required(outcomes.Concat(details), issues, "ServiceCode", "SortOrder", "LocalizationKey");
        Required(steps, issues, "ServiceCode", "StepNumber", "StepName", "Description", "IsActive");
        Required(roles, issues, "RoleCode", "Name", "IsActive");
        Required(stepRoles, issues, "ServiceCode", "StepNumber", "RoleName", "AssignmentMode", "IsRequired");
        Required(localizations, issues, "ResourceKey", "Culture", "Value");
        Required(rules, issues, "ServiceCode", "SLAType", "Rule");

        Unique(services, issues, "ServiceCode");
        Unique(roles, issues, "RoleCode");
        Unique(roles, issues, "Name");
        Unique(localizations, issues, "ResourceKey", "Culture");
        Unique(steps, issues, "ServiceCode", "StepNumber");
        Unique(stepRoles, issues, "ServiceCode", "StepNumber", "RoleName");
        foreach (var children in new[] { outcomes, details })
        {
            Unique(children, issues, "ServiceCode", "SortOrder");
            Unique(children, issues, "ServiceCode", "LocalizationKey");
            PositiveInteger(children, issues, "SortOrder");
        }
        PositiveInteger(steps.Concat(stepRoles), issues, "StepNumber");
        foreach (var row in steps.Concat(roles)) ValidateBoolean(row, "IsActive", issues);
        foreach (var row in stepRoles) ValidateBoolean(row, "IsRequired", issues);

        var serviceCodes = Set(services, "ServiceCode");
        foreach (var row in outcomes.Concat(details).Concat(steps).Concat(stepRoles).Concat(rules))
            Reference(row, "ServiceCode", serviceCodes, "UnknownService", issues);
        var roleNames = Set(roles, "Name");
        foreach (var row in stepRoles) Reference(row, "RoleName", roleNames, "UnknownRole", issues);
        var stepKeys = new HashSet<string>(steps.Where(r => r.Integer("StepNumber") > 0)
            .Select(r => Composite(r.Key("ServiceCode"), r.Integer("StepNumber")!.Value.ToString(CultureInfo.InvariantCulture))), Comparer);
        foreach (var row in stepRoles.Where(r => r.Integer("StepNumber") > 0 && r.Key("ServiceCode").Length > 0))
            if (!stepKeys.Contains(Composite(row.Key("ServiceCode"), row.Integer("StepNumber")!.Value.ToString(CultureInfo.InvariantCulture))))
                Add(issues, "UnknownStep", "Step role references an unknown service step.", row.Sheet, row.RowNumber, "StepNumber");

        var resourceKeys = Set(localizations, "ResourceKey");
        var englishKeys = Set(localizations.Where(x => Comparer.Equals(x.Key("Culture"), "en") && !string.IsNullOrWhiteSpace(x["Value"])), "ResourceKey");
        foreach (var row in services)
            foreach (var column in new[] { "TitleKey", "ActivitiesKey", "SLAKey" }) CheckLocalization(row, column, resourceKeys, englishKeys, issues);
        foreach (var row in outcomes.Concat(details)) CheckLocalization(row, "LocalizationKey", resourceKeys, englishKeys, issues);

        foreach (var row in services)
        {
            CheckList(row, "OutcomeKeys", outcomes, issues);
            CheckList(row, "DetailsKeys", details, issues);
        }
        result.Services = services.Select(row => new WorkbookService(row,
            Children(row, outcomes), Children(row, details))).ToArray();
    }

    private static IReadOnlyList<WorkbookRow> Children(WorkbookRow service, IReadOnlyList<WorkbookRow> rows) =>
        rows.Where(x => service.Key("ServiceCode").Length > 0 && Comparer.Equals(x.Key("ServiceCode"), service.Key("ServiceCode")))
            .OrderBy(x => x.Integer("SortOrder") ?? int.MaxValue).ToArray();

    private static void CheckList(WorkbookRow service, string column, IReadOnlyList<WorkbookRow> children, List<WorkbookIssue> issues)
    {
        var listed = service[column].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var normalized = Children(service, children).Select(x => x.Key("LocalizationKey")).Where(x => x.Length > 0).ToArray();
        if (!listed.SequenceEqual(normalized, Comparer))
            Add(issues, "RelationshipMismatch", $"{column} does not match the ordered normalized rows.", service.Sheet, service.RowNumber, column);
    }

    private static void Required(IEnumerable<WorkbookRow> rows, List<WorkbookIssue> issues, params string[] columns)
    {
        foreach (var row in rows)
            foreach (var column in columns)
                if (string.IsNullOrWhiteSpace(row[column])) Add(issues, "RequiredValue", $"{column} is required.", row.Sheet, row.RowNumber, column);
    }

    private static void Unique(IEnumerable<WorkbookRow> rows, List<WorkbookIssue> issues, params string[] columns)
    {
        var seen = new Dictionary<string, WorkbookRow>(Comparer);
        foreach (var row in rows)
        {
            var values = columns.Select(row.Key).ToArray();
            if (values.Any(string.IsNullOrEmpty)) continue;
            // Numeric key components compare by value, not their Excel text representation.
            for (var i = 0; i < columns.Length; i++)
                if ((columns[i] == "SortOrder" || columns[i] == "StepNumber") && row.Integer(columns[i]) is int number)
                    values[i] = number.ToString(CultureInfo.InvariantCulture);
            var key = Composite(values);
            if (seen.TryGetValue(key, out var first))
                Add(issues, "DuplicateKey", $"Duplicate {string.Join("/", columns)}; first seen at row {first.RowNumber}.", row.Sheet, row.RowNumber, string.Join("/", columns));
            else seen[key] = row;
        }
    }

    private static string Composite(params string[] values) => string.Concat(values.Select(x => $"{x.Length}:{x}"));
    private static HashSet<string> Set(IEnumerable<WorkbookRow> rows, string column) => new(rows.Select(x => x.Key(column)).Where(x => x.Length > 0), Comparer);
    private static void Reference(WorkbookRow row, string column, HashSet<string> keys, string code, List<WorkbookIssue> issues)
    {
        var value = row.Key(column);
        if (value.Length > 0 && !keys.Contains(value)) Add(issues, code, $"Unknown {column} '{value}'.", row.Sheet, row.RowNumber, column);
    }
    private static void CheckLocalization(WorkbookRow row, string column, HashSet<string> keys, HashSet<string> englishKeys, List<WorkbookIssue> issues)
    {
        var key = row.Key(column);
        if (key.Length == 0) return;
        if (!keys.Contains(key)) Add(issues, "UnknownLocalizationKey", $"Unknown {column} '{key}'.", row.Sheet, row.RowNumber, column);
        else if (!englishKeys.Contains(key)) Add(issues, "MissingEnglishLocalization", $"Localization key '{key}' has no English value.", row.Sheet, row.RowNumber, column);
    }
    private static void PositiveInteger(IEnumerable<WorkbookRow> rows, List<WorkbookIssue> issues, string column)
    {
        foreach (var row in rows)
            if (row.Key(column).Length > 0 && !(row.Integer(column) > 0)) Add(issues, "InvalidInteger", $"{column} must be a positive integer.", row.Sheet, row.RowNumber, column);
    }
    private static void ValidateBoolean(WorkbookRow row, string column, List<WorkbookIssue> issues)
    {
        if (row.Key(column).Length > 0 && row.Boolean(column) == null) Add(issues, "InvalidBoolean", $"{column} must be 0, 1, true or false.", row.Sheet, row.RowNumber, column);
    }
    private static void Add(List<WorkbookIssue> issues, string code, string message, string sheet, uint row = 0,
        string? column = null, WorkbookIssueSeverity severity = WorkbookIssueSeverity.Error) =>
        issues.Add(new WorkbookIssue(severity, code, message, sheet, row, column));
}