using ResourceryPlatformWorkflow.Mailing.Localization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Localization;

namespace ResourceryPlatformWorkflow.Mailing.Permissions;

public class MailingPermissionDefinitionProvider : PermissionDefinitionProvider
{
    public override void Define(IPermissionDefinitionContext context)
    {
        var projectsGroup = context.AddGroup(
            MailingPermissions.GroupName,
            L("Permission:Mailing")
        );
        var projectsPermissions = projectsGroup.AddPermission(
            MailingPermissions.Mails.Default,
            L("Permission:Mailing.Mail")
        );
        projectsPermissions.AddChild(
            MailingPermissions.Mails.SendMail,
            L("Permission:Mailing:SendMail")
        );
     
    }

    private static LocalizableString L(string name)
    {
        return LocalizableString.Create<MailingResource>(name);
    }
}
