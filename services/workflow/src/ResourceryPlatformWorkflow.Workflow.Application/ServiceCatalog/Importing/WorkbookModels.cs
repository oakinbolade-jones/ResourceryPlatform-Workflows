#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ResourceryPlatformWorkflow.Workflow.ServiceCatalog.Importing;

public enum WorkbookIssueSeverity { Warning, Error }

public sealed record WorkbookIssue(WorkbookIssueSeverity Severity, string Code, string Message,
    string Sheet, uint Row = 0, string? Column = null);

/// <summary>Raw, untrimmed cell values keyed by the exact column header.</summary>
public sealed record WorkbookRow(string Sheet, uint RowNumber, IReadOnlyDictionary<string, string> Values)
{
    public string this[string header] => Values.TryGetValue(header, out var value) ? value : string.Empty;
    public string Key(string header) => this[header].Trim();
    public int? Integer(string header) => decimal.TryParse(Key(header), NumberStyles.Float,
        CultureInfo.InvariantCulture, out var value) && value == decimal.Truncate(value) &&
        value >= int.MinValue && value <= int.MaxValue ? (int)value : null;
    public bool? Boolean(string header) => Key(header) switch
    {
        "1" => true, "0" => false, var text when text.Equals("true", StringComparison.OrdinalIgnoreCase) => true,
        var text when text.Equals("false", StringComparison.OrdinalIgnoreCase) => false, _ => null
    };
}

/// <summary>A service and its independently sourced, ordered outcome/detail rows.</summary>
public sealed record WorkbookService(WorkbookRow Service, IReadOnlyList<WorkbookRow> Outcomes,
    IReadOnlyList<WorkbookRow> Details);

/// <summary>Physical worksheet data, including header, empty and unmapped cells.</summary>
public sealed record WorkbookRawCell(string? Reference, string? DataType, string Value, string? Formula);
public sealed record WorkbookRawRow(string Sheet, uint RowNumber, IReadOnlyList<WorkbookRawCell> Cells);

public sealed class WorkbookReadResult
{
    public IReadOnlyDictionary<string, IReadOnlyList<WorkbookRow>> Sheets { get; internal set; } =
        new Dictionary<string, IReadOnlyList<WorkbookRow>>();
    public IReadOnlyList<WorkbookService> Services { get; internal set; } = Array.Empty<WorkbookService>();
    public IReadOnlyList<WorkbookRawRow> RawRows { get; internal set; } = Array.Empty<WorkbookRawRow>();
    public IReadOnlyList<WorkbookIssue> Issues { get; internal set; } = Array.Empty<WorkbookIssue>();
    public bool HasErrors => Issues.Any(x => x.Severity == WorkbookIssueSeverity.Error);
    public IReadOnlyList<WorkbookRow> Rows(string sheet) =>
        Sheets.TryGetValue(sheet, out var rows) ? rows : Array.Empty<WorkbookRow>();
}