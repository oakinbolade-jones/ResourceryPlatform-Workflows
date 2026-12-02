using System;
using System.IO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace ResourceryPlatformWorkflow.Mailing.EntityFrameworkCore;

public class MailingDbContextFactory : IDesignTimeDbContextFactory<MailingDbContext>
{
    public MailingDbContext CreateDbContext(string[] args)
    {
        var configuration = BuildConfiguration();

        var builder = new DbContextOptionsBuilder<MailingDbContext>().UseSqlServer(
            GetConnectionStringFromConfiguration()
        );

        return new MailingDbContext(builder.Options);
    }

    private static string GetConnectionStringFromConfiguration()
    {
        return BuildConfiguration().GetConnectionString(MailingDbProperties.ConnectionStringName);
    }

    private static IConfigurationRoot BuildConfiguration()
    {
        var directory = new DirectoryInfo(Directory.GetCurrentDirectory());

        while (directory != null)
        {
            var hostDirectory = Path.Combine(
                directory.FullName,
                "services",
                "mailing",
                "host",
                "ResourceryPlatformWorkflow.Mailing.HttpApi.Host"
            );

            if (File.Exists(Path.Combine(hostDirectory, "appsettings.json")))
            {
                return new ConfigurationBuilder()
                    .SetBasePath(hostDirectory)
                    .AddJsonFile("appsettings.json", false)
                    .AddJsonFile("appsettings.Staging.json", true)
                    .AddJsonFile("appsettings.Production.json", true)
                    .AddEnvironmentVariables()
                    .Build();
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException(
            "Could not locate the mailing host appsettings.json file for EF design-time configuration."
        );
    }
}
