using System;
using System.Net.Http;
using Azure.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ResourceryPlatformWorkflow.Workflow.CorrespondenceDocumentStorage;

namespace ResourceryPlatformWorkflow.Workflow.CorrespondenceGraphPublishing;

/// <summary>Explicit registration for trusted internal integration; never replaces the legacy publisher.</summary>
public static class CorrespondenceGraphPublisherServiceCollectionExtensions
{
    public static IServiceCollection AddCorrespondenceGraphPublisher(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        var section = configuration.GetSection("CorrespondenceGraphPublisher");
        var options = new CorrespondenceGraphPublisherOptions
        {
            Enabled = section.GetValue<bool>("Enabled"),
            ApplicationTenantId = section["ApplicationTenantId"],
            TenantId = section["TenantId"], ClientId = section["ClientId"], ClientSecret = section["ClientSecret"],
            SiteId = section["SiteId"], DriveId = section["DriveId"], FolderId = section["FolderId"],
            UploadHost = section["UploadHost"]
        };
        options.Validate();
        services.AddSingleton(options);
        services.AddSingleton(_ => new ClientSecretCredential(options.TenantId, options.ClientId, options.ClientSecret));
        // Do not use the shared HTTP pipeline: it may log preauthenticated upload URLs or follow redirects.
        services.AddSingleton(_ => new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false }));
        services.AddTransient<CorrespondenceGraphPublisher>(sp => new CorrespondenceGraphPublisher(
            sp.GetRequiredService<ICorrespondenceDocumentStorage>(), options,
            sp.GetRequiredService<ClientSecretCredential>(), sp.GetRequiredService<HttpClient>()));
        return services;
    }
}