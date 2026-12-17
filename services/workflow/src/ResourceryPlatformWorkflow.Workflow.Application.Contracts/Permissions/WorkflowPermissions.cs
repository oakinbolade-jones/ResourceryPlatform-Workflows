using Volo.Abp.Reflection;

namespace ResourceryPlatformWorkflow.Workflow.Permissions;

public class WorkflowPermissions
{
    public const string GroupName = "Workflows";

    public static class CatalogueImportStaging
    {
        public const string Default = GroupName + ".CatalogueImportStaging";
        public const string Create = Default + ".Create";
        public const string View = Default + ".View";
    }

    // Reserved only: this slice does not register or grant it while minute writes are blocked.
    public static class IncomingCorrespondences
    {
        public const string RecordMinute = GroupName + ".IncomingCorrespondences.RecordMinute";
    }

    public static class Departments
    {
        public const string Default = GroupName + ".Departments";
        public const string Create = Default + ".Create";
        public const string Update = Default + ".Update";
        public const string Delete = Default + ".Delete";
    }

    public static class ServiceCenters
    {
        public const string Default = GroupName + ".ServiceCenters";
        public const string Create = Default + ".Create";
        public const string Update = Default + ".Update";
        public const string Delete = Default + ".Delete";
        public const string View = Default + ".View";
        public const string List = Default + ".List";
    }

    public static class Services
    {
        public const string Default = GroupName + ".Services";
        public const string Create = Default + ".Create";
        public const string Update = Default + ".Update";
        public const string Delete = Default + ".Delete";
    }

    public static class Requests
    {
        public const string Default = GroupName + ".Requests";
        public const string Create = Default + ".Create";
        public const string Update = Default + ".Update";
        public const string Delete = Default + ".Delete";
    }

    public static class RequestDocuments
    {
        public const string Default = GroupName + ".RequestDocuments";
        public const string Create = Default + ".Create";
        public const string Update = Default + ".Update";
        public const string Delete = Default + ".Delete";
    }

    public static class ServiceWorkflows
    {
        public const string Default = GroupName + ".ServiceWorkflows";
        public const string Create = Default + ".Create";
        public const string Update = Default + ".Update";
        public const string Delete = Default + ".Delete";
    }

    public static class ServiceWorkflowSteps
    {
        public const string Default = GroupName + ".ServiceWorkflowSteps";
        public const string Create = Default + ".Create";
        public const string Update = Default + ".Update";
        public const string Delete = Default + ".Delete";
    }

    public static class ServiceWorkflowInstances
    {
        public const string Default = GroupName + ".ServiceWorkflowInstances";
        public const string Create = Default + ".Create";
        public const string Update = Default + ".Update";
        public const string Delete = Default + ".Delete";
    }

    public static class ServiceWorkflowTasks
    {
        public const string Default = GroupName + ".ServiceWorkflowTasks";
        public const string Create = Default + ".Create";
        public const string Update = Default + ".Update";
        public const string Delete = Default + ".Delete";
    }

    public static class ServiceWorkflowHistory
    {
        public const string Default = GroupName + ".ServiceWorkflowHistory";
        public const string Create = Default + ".Create";
        public const string Update = Default + ".Update";
        public const string Delete = Default + ".Delete";
    }

    public static class Transcriptions
    {
        public const string Default = GroupName + ".Transcriptions";
        public const string Create = Default + ".Create";
        public const string Update = Default + ".Update";
        public const string Delete = Default + ".Delete";
        public const string View = Default + ".View";
        public const string List = Default + ".List";
    }

    public static class TranscriptionDistributions
    {
        public const string Default = GroupName + ".TranscriptionDistributions";
        public const string Create = Default + ".Create";
        public const string Update = Default + ".Update";
        public const string Delete = Default + ".Delete";
        public const string View = Default + ".View";
        public const string List = Default + ".List";
    }

    public static string[] GetAll()
    {
        return ReflectionHelper.GetPublicConstantsRecursively(typeof(WorkflowPermissions));
    }
}
