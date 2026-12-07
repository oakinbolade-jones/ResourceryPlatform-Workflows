using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.MultiTenancy;

namespace ResourceryPlatformWorkflow.Workflow.Transcriptions;

public class TranscriptionDistributionDataSeedContributor(
    ICurrentTenant currentTenant,
    IRepository<TranscriptionDistribution, Guid> repository
) : IDataSeedContributor, ITransientDependency
{
    public async Task SeedAsync(DataSeedContext context)
    {
        using (currentTenant.Change(context.TenantId))
        {
            var recipients = new[]
            {
                new
                {
                    Email = "oakinbolade-jones@ecowas.int",
                    FirstName = "Oluropo",
                    Surname = "Akinbolade-Jones"
                },
                new
                {
                    Email = "ropojones@gmail.com",
                    FirstName = "Oluropo",
                    Surname = "Akinbolade-Jones"
                }
            };

            foreach (var recipient in recipients)
            {
                if (await repository.AnyAsync(x => x.Email == recipient.Email))
                {
                    continue;
                }

                await repository.InsertAsync(new TranscriptionDistribution(
                    Guid.NewGuid(),
                    recipient.Email,
                    recipient.FirstName,
                    recipient.Surname,
                    string.Empty,
                    true
                ), autoSave: true);
            }
        }
    }
}
