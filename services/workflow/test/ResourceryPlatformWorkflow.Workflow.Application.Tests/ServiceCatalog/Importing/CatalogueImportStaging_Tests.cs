using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using ResourceryPlatformWorkflow.Workflow.CatalogueImportStaging;
using ResourceryPlatformWorkflow.Workflow.Permissions;
using Volo.Abp;
using Xunit;

namespace ResourceryPlatformWorkflow.Workflow.ServiceCatalog.Importing.Tests;

public class CatalogueImportStaging_Tests
{
    [Fact]
    public void Staging_app_service_is_not_exposed_as_a_conventional_remote_service()
    {
        Assert.False(typeof(CatalogueImportStagingAppService).GetCustomAttribute<RemoteServiceAttribute>()!.IsEnabled);
    }

    [Fact]
    public void Source_workbook_passes_package_preflight()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "serviceworkflows", "DCP_Service_Workflow_Seed_Data.xlsx")))
            directory = directory.Parent;
        Validate(File.ReadAllBytes(Path.Combine(directory!.FullName, "serviceworkflows", "DCP_Service_Workflow_Seed_Data.xlsx")));
    }

    [Fact]
    public void Rejects_invalid_and_oversized_expanded_packages()
    {
        Assert.IsType<UserFriendlyException>(Assert.Throws<TargetInvocationException>(() => Validate(new byte[] { 1, 2, 3 })).InnerException);
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
        using (var entry = zip.CreateEntry("large.bin").Open())
            entry.Write(new byte[8 * 1024 * 1024 + 1]);
        Assert.IsType<UserFriendlyException>(Assert.Throws<TargetInvocationException>(() => Validate(buffer.ToArray())).InnerException);
    }

    [Theory]
    [InlineData(nameof(CatalogueImportStagingAppService.StageAsync), WorkflowPermissions.CatalogueImportStaging.Create)]
    [InlineData(nameof(CatalogueImportStagingAppService.GetAsync), WorkflowPermissions.CatalogueImportStaging.View)]
    [InlineData(nameof(CatalogueImportStagingAppService.GetRowsAsync), WorkflowPermissions.CatalogueImportStaging.View)]
    [InlineData(nameof(CatalogueImportStagingAppService.GetWorkbookAsync), WorkflowPermissions.CatalogueImportStaging.View)]
    [InlineData(nameof(CatalogueImportStagingAppService.GetServicePreviewAsync), WorkflowPermissions.CatalogueImportStaging.View)]
    public void Service_methods_require_dedicated_permission(string method, string policy)
    {
        Assert.Equal(policy, typeof(CatalogueImportStagingAppService).GetMethod(method)!.GetCustomAttribute<AuthorizeAttribute>()!.Policy);
    }

    private static void Validate(byte[] bytes) => typeof(CatalogueImportStagingAppService)
        .GetMethod("ValidatePackage", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, new object[] { bytes });
}