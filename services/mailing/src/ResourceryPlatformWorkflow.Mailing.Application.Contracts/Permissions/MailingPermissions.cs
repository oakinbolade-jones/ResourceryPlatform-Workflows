using Volo.Abp.Reflection;

namespace ResourceryPlatformWorkflow.Mailing.Permissions;

public class MailingPermissions
{
    public const string GroupName = "Mailing";

    public static class Mails
    {
        public const string Default = GroupName + ".Mail";

      public const string SendMail = GroupName + ".SendMail";
        
    }

    public static string[] GetAll()
    {
        return ReflectionHelper.GetPublicConstantsRecursively(typeof(MailingPermissions));
    }
}
