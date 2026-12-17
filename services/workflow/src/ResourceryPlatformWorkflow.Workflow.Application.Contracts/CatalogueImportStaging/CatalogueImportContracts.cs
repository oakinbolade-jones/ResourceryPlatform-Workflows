using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Application.Services;

namespace ResourceryPlatformWorkflow.Workflow.CatalogueImportStaging;

/// <summary>Limits for draft workbook staging.</summary>
public static class CatalogueImportLimits
{
    public const int MaxFileBytes = 10 * 1024 * 1024;
    public const int MaxRequestBytes = MaxFileBytes + 65536;
    public const int MaxRows = 2000;
    // Increment whenever the interpretation or staged representation changes.
    public const int SchemaVersion = 2;
}

/// <summary>A staged batch; no catalogue or workflow has been published.</summary>
public sealed record CatalogueImportBatchDto(Guid Id, string FileHash, int SchemaVersion, int RowCount, string IssuesJson);

/// <summary>A physical source row and its validation issues.</summary>
public sealed record CatalogueImportRowDto(int Ordinal, string Sheet, long SourceRow, string PayloadJson, string IssuesJson);

/// <summary>A bounded page of staged source rows.</summary>
public sealed record CatalogueImportRowsDto(int TotalCount, IReadOnlyList<CatalogueImportRowDto> Items);

/// <summary>Source values for review only; an organization label is not an Identity mapping.</summary>
public sealed record CatalogueImportServicePreviewDto(
    long SourceRow, string ServiceCode, string Title, string Activities, string TitleKey,
    string ActivitiesKey, string DivisionOrOffice, string SourceDocument, string SourcePage,
    int OutcomeCount, int DetailCount, IReadOnlyList<CatalogueImportPreviewIssueDto> RowIssues);

public sealed record CatalogueImportPreviewIssueDto(string Severity, string Code, string Message, string Column);

public sealed record CatalogueImportServicePreviewPageDto(int TotalCount, IReadOnlyList<CatalogueImportServicePreviewDto> Items);

/// <summary>Internal staging service, exposed only through the dedicated upload controller.</summary>
[RemoteService(IsEnabled = false)]
public interface ICatalogueImportStagingAppService : IApplicationService
{
    Task<CatalogueImportBatchDto> StageAsync(byte[] content);
    Task<CatalogueImportBatchDto> GetAsync(Guid id);
    Task<byte[]> GetWorkbookAsync(Guid id);
    Task<CatalogueImportRowsDto> GetRowsAsync(Guid id, int skipCount, int maxResultCount);
    Task<CatalogueImportServicePreviewPageDto> GetServicePreviewAsync(Guid id, int skipCount, int maxResultCount);
}