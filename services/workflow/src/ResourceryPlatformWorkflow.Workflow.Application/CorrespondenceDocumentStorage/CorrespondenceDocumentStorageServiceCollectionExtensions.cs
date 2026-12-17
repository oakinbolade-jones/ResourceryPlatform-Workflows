using System;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ResourceryPlatformWorkflow.Workflow.CorrespondenceDocumentStorage;

public static class CorrespondenceDocumentStorageServiceCollectionExtensions
{
    /// <summary>Call explicitly from a trusted host with its actual, absolute web root.</summary>
    public static IServiceCollection AddLocalCorrespondenceDocumentStorage(
        this IServiceCollection services, IConfiguration configuration, string webRootPath)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddSingleton<ICorrespondenceDocumentStorage>(_ => new LocalCorrespondenceDocumentStorage(
            new LocalCorrespondenceStorageOptions
            {
                RootPath = configuration["CorrespondenceStorage:RootPath"],
                WebRootPath = webRootPath,
                MaxBytes = configuration.GetValue<long?>("CorrespondenceStorage:MaxBytes") ?? LocalCorrespondenceStorageOptions.DefaultMaxBytes
            }));
        return services;
    }
}