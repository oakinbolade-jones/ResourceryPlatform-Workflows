using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;
using ResourceryPlatformWorkflow.Administration.EntityFrameworkCore;
using ResourceryPlatformWorkflow.Workflow.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Configuration;
using Azure.Identity;

namespace ResourceryPlatformWorkflow.Workflow;

public class Program
{
    public static async Task<int> Main(string[] args)
    {
        ResourceryPlatformWorkflowLogging.Initialize();


        try
        {
            Log.Information("Starting web host.");

            var builder = WebApplication.CreateBuilder(args);
            builder.AddServiceDefaults();
            builder.AddSharedEndpoints();
            
            // Read the Key Vault address
            var vaultUri = builder.Configuration["Azure:KeyVault:KeyVaultUri"];

            // Register Azure Key Vault
            if (!string.IsNullOrWhiteSpace(vaultUri))
            {
                builder.Configuration.AddAzureKeyVault(
                    new Uri(vaultUri),
                    new DefaultAzureCredential()
                );
            }
            var maxUploadSizeBytes = builder.Configuration.GetValue<long?>("Upload:MaxRequestBodySizeBytes")
                ?? ((4L * 1024 * 1024 * 1024) - 1);
            builder.Services.Configure<FormOptions>(options =>
            {
                options.MultipartBodyLengthLimit = maxUploadSizeBytes;
                options.ValueLengthLimit = int.MaxValue;
            });

            builder.WebHost.ConfigureKestrel(options =>
            {
                options.Limits.MaxRequestBodySize = null; // Allow large video uploads
            });

            builder.AddSqlServerDbContext<AdministrationDbContext>(
                connectionName: ResourceryPlatformWorkflowNames.AdministrationDb,
                configure => configure.DisableRetry = true
            );
            builder.AddSqlServerDbContext<WorkflowDbContext>(
                connectionName: ResourceryPlatformWorkflowNames.WorkflowDb,
                configure => configure.DisableRetry = true
            );

            builder.Host.AddAppSettingsSecretsJson().UseAutofac().UseSerilog();

            await builder.AddApplicationAsync<WorkflowHttpApiHostModule>();

            var app = builder.Build();

            await app.InitializeApplicationAsync();

            await app.RunAsync();

            return 0;
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Host terminated unexpectedly!");
            return 1;
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }
}
