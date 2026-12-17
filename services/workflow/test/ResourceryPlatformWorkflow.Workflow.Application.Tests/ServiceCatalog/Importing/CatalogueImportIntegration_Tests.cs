using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Microsoft.Extensions.DependencyInjection;
using ResourceryPlatformWorkflow.Workflow.Catalogue;
using ResourceryPlatformWorkflow.Workflow.CatalogueImportStaging;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.MultiTenancy;
using Xunit;

namespace ResourceryPlatformWorkflow.Workflow.ServiceCatalog.Importing.Tests;

public class CatalogueImportIntegration_Tests : WorkflowApplicationTestBase
{
    [Fact]
    public void Staging_service_resolves_with_production_repository_registration()
    {
        Assert.NotNull(GetRequiredService<ICatalogueImportStagingAppService>());
        Assert.NotNull(GetRequiredService<IRepository<CatalogueImportBatch, Guid>>());
        Assert.NotNull(GetRequiredService<IRepository<CatalogueImportRow, Guid>>());
    }

    [Fact]
    public async Task Reimport_preserves_physical_rows_and_isolates_tenants()
    {
        var service = GetRequiredService<ICatalogueImportStagingAppService>();
        var tenant = GetRequiredService<ICurrentTenant>();
        var firstTenant = Guid.NewGuid();
        var secondTenant = Guid.NewGuid();
        var bytes = CreateWorkbook();
        Guid batchId;
        using (tenant.Change(firstTenant))
        {
            var first = await service.StageAsync(bytes);
            var repeat = await service.StageAsync(bytes);
            Assert.Equal(first.Id, repeat.Id);
            Assert.Equal(CatalogueImportLimits.SchemaVersion, first.SchemaVersion);
            Assert.Equal(4, first.RowCount); // header, duplicate rows, and empty physical row
            Assert.Contains("DuplicateKey", first.IssuesJson);
            Assert.Contains("OrganizationUnitMappingRequired", first.IssuesJson);
            var rows = await service.GetRowsAsync(first.Id, 0, 100);
            Assert.Equal(4, rows.Items.Count);
            Assert.Contains("unmapped", rows.Items[1].PayloadJson);
            Assert.Single(rows.Items.Where(x => x.IssuesJson.Contains("DuplicateKey")));
            Assert.Equal(bytes, await service.GetWorkbookAsync(first.Id));
            var preview = await service.GetServicePreviewAsync(first.Id, 0, 100);
            Assert.Equal(2, preview.TotalCount);
            Assert.Contains(preview.Items[1].RowIssues, issue => issue.Code == "DuplicateKey");
            await WithUnitOfWorkAsync(async () =>
            {
                Assert.Equal(1, await GetRequiredService<IRepository<CatalogueImportBatch, Guid>>().GetCountAsync());
                Assert.Equal(4, await GetRequiredService<IRepository<CatalogueImportRow, Guid>>().GetCountAsync());
            });
            batchId = first.Id;
        }
        using (tenant.Change(secondTenant))
        {
            await Assert.ThrowsAsync<EntityNotFoundException>(() => service.GetAsync(batchId));
            await Assert.ThrowsAsync<EntityNotFoundException>(() => service.GetRowsAsync(batchId, 0, 100));
            await Assert.ThrowsAsync<EntityNotFoundException>(() => service.GetWorkbookAsync(batchId));
            await Assert.ThrowsAsync<EntityNotFoundException>(() => service.GetServicePreviewAsync(batchId, 0, 1));
            var other = await service.StageAsync(bytes);
            Assert.NotEqual(batchId, other.Id);
        }
        using (tenant.Change(null))
            await Assert.ThrowsAsync<EntityNotFoundException>(() => service.GetServicePreviewAsync(batchId, 0, 1));
        await WithUnitOfWorkAsync(async () =>
        {
            Assert.Equal(0, await GetRequiredService<IRepository<CatalogService, Guid>>().GetCountAsync());
        });
    }

    [Fact]
    public async Task Host_reimport_is_idempotent_and_changed_bytes_create_a_new_batch()
    {
        var service = GetRequiredService<ICatalogueImportStagingAppService>();
        var tenant = GetRequiredService<ICurrentTenant>();
        var original = CreateWorkbook();
        var changed = CreateWorkbook("S2");

        using (tenant.Change(null))
        {
            var first = await service.StageAsync(original);
            var repeat = await service.StageAsync(original);
            var different = await service.StageAsync(changed);
            Assert.Equal(first.Id, repeat.Id);
            Assert.NotEqual(first.Id, different.Id);
            Assert.Equal(original, await service.GetWorkbookAsync(first.Id));
            Assert.Equal(changed, await service.GetWorkbookAsync(different.Id));

            await WithUnitOfWorkAsync(async () =>
            {
                Assert.Equal(2, await GetRequiredService<IRepository<CatalogueImportBatch, Guid>>().GetCountAsync());
                Assert.Equal(8, await GetRequiredService<IRepository<CatalogueImportRow, Guid>>().GetCountAsync());
            });

            using (tenant.Change(Guid.NewGuid()))
            {
                await Assert.ThrowsAsync<EntityNotFoundException>(() => service.GetAsync(first.Id));
                await Assert.ThrowsAsync<EntityNotFoundException>(() => service.GetRowsAsync(first.Id, 0, 100));
                await Assert.ThrowsAsync<EntityNotFoundException>(() => service.GetWorkbookAsync(first.Id));
                await Assert.ThrowsAsync<EntityNotFoundException>(() => service.GetServicePreviewAsync(first.Id, 0, 100));
            }
        }
    }

    private static byte[] CreateWorkbook(string serviceCode = "S1")
    {
        using var stream = new MemoryStream();
        using (var document = SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook, true))
        {
            var book = document.AddWorkbookPart();
            book.Workbook = new Workbook(new Sheets());
            var part = book.AddNewPart<WorksheetPart>();
            part.Worksheet = new Worksheet(new SheetData(
                new Row(Cell("A1", "ServiceCode")) { RowIndex = 1 },
                new Row(Cell("A2", serviceCode), Cell("B2", "unmapped")) { RowIndex = 2 },
                new Row(Cell("A3", serviceCode)) { RowIndex = 3 },
                new Row { RowIndex = 4 }));
            book.Workbook.Sheets!.Append(new Sheet { Name = "Services", SheetId = 1, Id = book.GetIdOfPart(part) });
        }
        return stream.ToArray();
    }

    private static Cell Cell(string reference, string value) => new()
    {
        CellReference = reference,
        DataType = CellValues.InlineString,
        InlineString = new InlineString(new Text(value))
    };
}