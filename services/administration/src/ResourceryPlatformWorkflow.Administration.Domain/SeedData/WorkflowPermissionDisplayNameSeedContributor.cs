using System;
using System.Threading.Tasks;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.MultiTenancy;
using Volo.Abp.PermissionManagement;

namespace ResourceryPlatformWorkflow.Administration.SeedData;

public class WorkflowPermissionDisplayNameSeedContributor(
    ICurrentTenant currentTenant,
    IRepository<PermissionDefinitionRecord, Guid> permissionRepository
) : IDataSeedContributor, ITransientDependency
{
    private const string WorkflowPermissionPrefix = "Workflows.";
    private const string OldDisplayNamePrefix = "L:Workflow,";
    private const string NewDisplayNamePrefix = "L:Administration,";

    private readonly ICurrentTenant _currentTenant = currentTenant;
    private readonly IRepository<PermissionDefinitionRecord, Guid> _permissionRepository =
        permissionRepository;

    public async Task SeedAsync(DataSeedContext context)
    {
        if (context.TenantId.HasValue)
        {
            return;
        }

        using (_currentTenant.Change(context.TenantId))
        {
            var permissions = await _permissionRepository.GetListAsync(x =>
                x.Name.StartsWith(WorkflowPermissionPrefix)
                && x.DisplayName.StartsWith(OldDisplayNamePrefix)
            );

            foreach (var permission in permissions)
            {
                permission.DisplayName =
                    NewDisplayNamePrefix
                    + permission.DisplayName.Substring(OldDisplayNamePrefix.Length);

                await _permissionRepository.UpdateAsync(permission, autoSave: true);
            }
        }
    }
}