using System;
using System.Collections.Generic;
using System.Data.Common;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using System.Xml;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using ResourceryPlatformWorkflow.Workflow.Permissions;
using ResourceryPlatformWorkflow.Workflow.ServiceCatalog.Importing;
using Volo.Abp;
using Volo.Abp.Auditing;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Uow;

namespace ResourceryPlatformWorkflow.Workflow.CatalogueImportStaging;

[RemoteService(IsEnabled = false)]
public class CatalogueImportStagingAppService : WorkflowAppService, ICatalogueImportStagingAppService
{
    private readonly IRepository<CatalogueImportBatch, Guid> _batches;
    private readonly IRepository<CatalogueImportRow, Guid> _rows;
    private readonly IUnitOfWorkManager _unitOfWorkManager;

    public CatalogueImportStagingAppService(IRepository<CatalogueImportBatch, Guid> batches, IRepository<CatalogueImportRow, Guid> rows, IUnitOfWorkManager unitOfWorkManager)
    {
        _batches = batches;
        _rows = rows;
        _unitOfWorkManager = unitOfWorkManager;
    }

    [Authorize(WorkflowPermissions.CatalogueImportStaging.Create)]
    [DisableAuditing]
    [UnitOfWork(IsDisabled = true)]
    public virtual async Task<CatalogueImportBatchDto> StageAsync(byte[] content)
    {
        if (content == null || content.Length == 0 || content.Length > CatalogueImportLimits.MaxFileBytes)
            throw new UserFriendlyException("Workbook must be between 1 byte and 10 MiB.");
        var tenantId = CurrentTenant.Id;
        if (tenantId == Guid.Empty) throw new UserFriendlyException("Invalid tenant scope.");
        var scope = tenantId ?? Guid.Empty;
        var hash = Convert.ToHexString(SHA256.HashData(content));
        try
        {
            return await StageInTransactionAsync(content, tenantId, scope, hash);
        }
        catch (DbUpdateException ex) when (IsIdempotencyConflict(ex))
        {
            // A concurrent insert can win the unique index. Do not query using the
            // failed context/transaction, and never hide unrelated update failures.
            using var lookup = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: false);
            var winner = await FindBatchAsync(scope, hash);
            await lookup.CompleteAsync();
            if (winner == null) throw;
            return ToDto(winner);
        }
    }

    private async Task<CatalogueImportBatchDto> StageInTransactionAsync(byte[] content, Guid? tenantId, Guid scope, string hash)
    {
        using var unit = _unitOfWorkManager.Begin(requiresNew: true, isTransactional: true);
        var existing = await FindBatchAsync(scope, hash);
        if (existing != null)
        {
            await unit.CompleteAsync();
            return ToDto(existing);
        }

        ValidatePackage(content);
        using var stream = new MemoryStream(content, false);
        var parsed = new WorkbookReader().Read(stream);
        if (parsed.Issues.Any(x => x.Code == "InvalidWorkbook"))
            throw new UserFriendlyException("The uploaded workbook could not be read.");

        var sourceRows = parsed.RawRows;
        if (sourceRows.Count > CatalogueImportLimits.MaxRows || sourceRows.Any(x => x.Sheet.Length > 255))
            throw new UserFriendlyException("Workbook exceeds the 2,000 row limit.");
        var issues = parsed.Issues.ToList();
        issues.Add(new WorkbookIssue(WorkbookIssueSeverity.Error, "OrganizationUnitMappingRequired",
            "Catalogue services require verified tenant-scoped Identity organization unit mappings; none are supplied by the workbook.", "Services"));
        issues.Add(new WorkbookIssue(WorkbookIssueSeverity.Error, "RoleMappingRequired",
            "Workbook role names are not verified Identity role assignments.", "Roles"));
        issues.Add(new WorkbookIssue(WorkbookIssueSeverity.Error, "WorkflowReviewRequired",
            "Workflow completeness, branches, roles and SLA rules require review; nothing has been published.", "WorkflowSteps"));

        var batch = new CatalogueImportBatch(GuidGenerator.Create(), tenantId, hash, CatalogueImportLimits.SchemaVersion, content, JsonSerializer.Serialize(issues), sourceRows.Count);
        // Acquire the unique key before staging rows; everything commits atomically.
        await _batches.InsertAsync(batch, autoSave: true);
        var rowIssues = issues.Where(x => x.Row != 0).ToLookup(x => (x.Sheet, x.Row));
        var records = sourceRows.Select((row, i) => new CatalogueImportRow(GuidGenerator.Create(), tenantId,
            batch.Id, i, row.Sheet, row.RowNumber, JsonSerializer.Serialize(row.Cells),
            JsonSerializer.Serialize(rowIssues[(row.Sheet, row.RowNumber)]))).ToArray();
        await _rows.InsertManyAsync(records, autoSave: true);
        await unit.CompleteAsync();
        return ToDto(batch);
    }

    [Authorize(WorkflowPermissions.CatalogueImportStaging.View)]
    public virtual async Task<CatalogueImportBatchDto> GetAsync(Guid id)
    {
        var scope = CurrentTenant.Id ?? Guid.Empty;
        var batch = await _batches.FirstOrDefaultAsync(x => x.Id == id && x.TenantScopeId == scope);
        if (batch == null) throw new Volo.Abp.Domain.Entities.EntityNotFoundException(typeof(CatalogueImportBatch), id);
        return ToDto(batch);
    }

    [Authorize(WorkflowPermissions.CatalogueImportStaging.View)]
    public virtual async Task<byte[]> GetWorkbookAsync(Guid id)
    {
        var scope = CurrentTenant.Id ?? Guid.Empty;
        var batch = await _batches.FirstOrDefaultAsync(x => x.Id == id && x.TenantScopeId == scope);
        if (batch == null) throw new Volo.Abp.Domain.Entities.EntityNotFoundException(typeof(CatalogueImportBatch), id);
        return batch.WorkbookContent;
    }

    [Authorize(WorkflowPermissions.CatalogueImportStaging.View)]
    public virtual async Task<CatalogueImportRowsDto> GetRowsAsync(Guid id, int skipCount, int maxResultCount)
    {
        if (skipCount < 0 || maxResultCount < 1 || maxResultCount > 100)
            throw new UserFriendlyException("Invalid page; page size must be between 1 and 100.");
        var batch = await GetAsync(id);
        var scope = CurrentTenant.Id ?? Guid.Empty;
        var query = (await _rows.GetQueryableAsync()).Where(x => x.TenantScopeId == scope && x.BatchId == id)
            .OrderBy(x => x.Ordinal).Skip(skipCount).Take(maxResultCount);
        var page = await AsyncExecuter.ToListAsync(query);
        return new CatalogueImportRowsDto(batch.RowCount, page.Select(x => new CatalogueImportRowDto(x.Ordinal, x.Sheet, x.SourceRow, x.PayloadJson, x.IssuesJson)).ToArray());
    }

    [Authorize(WorkflowPermissions.CatalogueImportStaging.View)]
    [DisableAuditing]
    public virtual async Task<CatalogueImportServicePreviewPageDto> GetServicePreviewAsync(Guid id, int skipCount, int maxResultCount)
    {
        if (skipCount < 0 || maxResultCount < 1 || maxResultCount > 100)
            throw new UserFriendlyException("Invalid page; page size must be between 1 and 100.");
        if (CurrentTenant.Id == Guid.Empty) throw new UserFriendlyException("Invalid tenant scope.");
        var scope = CurrentTenant.Id ?? Guid.Empty;
        var batch = await _batches.FirstOrDefaultAsync(x => x.Id == id && x.TenantScopeId == scope);
        if (batch == null) throw new Volo.Abp.Domain.Entities.EntityNotFoundException(typeof(CatalogueImportBatch), id);
        return BuildServicePreview(batch, skipCount, maxResultCount);
    }

    internal static CatalogueImportServicePreviewPageDto BuildServicePreview(CatalogueImportBatch batch, int skipCount, int maxResultCount)
    {
        if (skipCount < 0 || maxResultCount < 1 || maxResultCount > 100)
            throw new UserFriendlyException("Invalid page; page size must be between 1 and 100.");
        if (batch.SchemaVersion != CatalogueImportLimits.SchemaVersion)
            throw new UserFriendlyException("This batch uses an unsupported staging version; stage the workbook again for review.");
        var content = batch.WorkbookContent;
        if (content == null || content.Length == 0 || content.Length > CatalogueImportLimits.MaxFileBytes ||
            !string.Equals(Convert.ToHexString(SHA256.HashData(content)), batch.FileHash, StringComparison.Ordinal))
            throw new UserFriendlyException("The staged workbook failed its integrity check.");
        ValidatePackage(content);
        using var stream = new MemoryStream(content, false);
        var parsed = new WorkbookReader().Read(stream);
        if (parsed.Issues.Any(x => x.Code == "InvalidWorkbook"))
            throw new UserFriendlyException("The staged workbook could not be read.");

        var rowIssues = parsed.Issues.Where(x => x.Sheet == "Services" && x.Row != 0).ToLookup(x => x.Row);
        var items = parsed.Services.Skip(skipCount).Take(maxResultCount).Select(service =>
        {
            var row = service.Service;
            return new CatalogueImportServicePreviewDto(row.RowNumber, row["ServiceCode"], row["Title"], row["Activities"],
                row["TitleKey"], row["ActivitiesKey"], row["DivisionOrOffice"], row["SourceDocument"], row["SourcePage"],
                service.Outcomes.Count, service.Details.Count,
                rowIssues[row.RowNumber].Select(x => new CatalogueImportPreviewIssueDto(x.Severity.ToString(), x.Code, x.Message, x.Column)).ToArray());
        }).ToArray();
        return new CatalogueImportServicePreviewPageDto(parsed.Services.Count, items);
    }

    private Task<CatalogueImportBatch> FindBatchAsync(Guid scope, string hash) =>
        _batches.FirstOrDefaultAsync(x => x.TenantScopeId == scope && x.FileHash == hash && x.SchemaVersion == CatalogueImportLimits.SchemaVersion);

    private static bool IsIdempotencyConflict(DbUpdateException exception)
    {
        for (Exception current = exception; current != null; current = current.InnerException)
        {
            if (current is not DbException databaseError) continue;
            var number = databaseError.GetType().GetProperty("Number")?.GetValue(databaseError);
            if (number is int sqlNumber && (sqlNumber == 2601 || sqlNumber == 2627) &&
                databaseError.Message.Contains("IX_CatalogueImportBatches_TenantScopeId_FileHash_SchemaVersion", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static CatalogueImportBatchDto ToDto(CatalogueImportBatch batch) => new(batch.Id, batch.FileHash, batch.SchemaVersion, batch.RowCount, batch.IssuesJson);

    private static void ValidatePackage(byte[] content)
    {
        try
        {
            using var input = new MemoryStream(content, false);
            using var archive = new ZipArchive(input, ZipArchiveMode.Read);
            if (archive.Entries.Count > 1024) throw new InvalidDataException();
            long total = 0;
            var rowCount = 0;
            var cellCount = 0;
            foreach (var entry in archive.Entries)
            {
                if (entry.Length > 8 * 1024 * 1024 || total + entry.Length > 16 * 1024 * 1024) throw new InvalidDataException();
                using var source = entry.Open();
                using var copy = new MemoryStream();
                var buffer = new byte[8192];
                int read;
                while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
                {
                    total += read;
                    if (total > 16 * 1024 * 1024) throw new InvalidDataException();
                    copy.Write(buffer, 0, read);
                }
                if (!entry.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)) continue;
                copy.Position = 0;
                using var xml = XmlReader.Create(copy, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 8 * 1024 * 1024 });
                while (xml.Read())
                {
                    if (xml.NodeType == XmlNodeType.Element && xml.LocalName == "row" && xml.NamespaceURI == "http://schemas.openxmlformats.org/spreadsheetml/2006/main" && ++rowCount > CatalogueImportLimits.MaxRows)
                        throw new InvalidDataException();
                    if (xml.NodeType == XmlNodeType.Element && xml.LocalName == "c" && xml.NamespaceURI == "http://schemas.openxmlformats.org/spreadsheetml/2006/main" && ++cellCount > 20000)
                        throw new InvalidDataException();
                    if ((xml.NodeType == XmlNodeType.Text || xml.NodeType == XmlNodeType.CDATA) && xml.Value.Length > 4096)
                        throw new InvalidDataException();
                }
            }
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or XmlException or ArgumentException or NotSupportedException)
        {
            throw new UserFriendlyException("Invalid or oversized workbook package.");
        }
    }
}