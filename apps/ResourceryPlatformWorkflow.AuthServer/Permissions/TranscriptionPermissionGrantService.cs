using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Identity;
using Volo.Abp.PermissionManagement;

namespace ResourceryPlatformWorkflow.AuthServer.Permissions;

public class TranscriptionPermissionGrantService : ITransientDependency
{
    private readonly IPermissionManager _permissionManager;
    private readonly IdentityUserManager _userManager;

    public TranscriptionPermissionGrantService(
        IPermissionManager permissionManager,
        IdentityUserManager userManager)
    {
        _permissionManager = permissionManager;
        _userManager = userManager;
    }

    public async Task GrantMissingAsync(string userNameOrEmail)
    {
        if (string.IsNullOrWhiteSpace(userNameOrEmail))
        {
            return;
        }

        var user = await _userManager.FindByNameAsync(userNameOrEmail)
            ?? await _userManager.FindByEmailAsync(userNameOrEmail);

        if (user != null)
        {
            await GrantMissingAsync(user);
        }
    }

    public async Task GrantMissingAsync(IdentityUser user)
    {
        ArgumentNullException.ThrowIfNull(user);

        foreach (var permissionName in GetPermissionNames())
        {
            var permission = await _permissionManager.GetAsync(
                permissionName,
                "U",
                user.Id.ToString());

            if (!permission.IsGranted)
            {
                await _permissionManager.SetAsync(
                    permissionName,
                    "U",
                    user.Id.ToString(),
                    true);
            }
        }
    }

    private static IEnumerable<string> GetPermissionNames()
    {
        yield return "Workflows.Transcriptions";
        yield return "Workflows.Transcriptions.Create";
        yield return "Workflows.Transcriptions.Update";
        yield return "Workflows.Transcriptions.Delete";
        yield return "Workflows.Transcriptions.View";
        yield return "Workflows.Transcriptions.List";
    }
}
