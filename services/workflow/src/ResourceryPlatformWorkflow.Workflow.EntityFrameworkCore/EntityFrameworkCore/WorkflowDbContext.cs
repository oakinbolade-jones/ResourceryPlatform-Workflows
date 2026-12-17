using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using ResourceryPlatformWorkflow.Workflow.Catalogue;
using ResourceryPlatformWorkflow.Workflow.CatalogueImportStaging;
using ResourceryPlatformWorkflow.Workflow.IncomingCorrespondences;
using ResourceryPlatformWorkflow.Workflow.Meetings;
using ResourceryPlatformWorkflow.Workflow.Requests;
using ResourceryPlatformWorkflow.Workflow.Services;
using ResourceryPlatformWorkflow.Workflow.Sla;
using ResourceryPlatformWorkflow.Workflow.ServiceWorkflows;
using ResourceryPlatformWorkflow.Workflow.Transcriptions;
using ResourceryPlatformWorkflow.Workflow.WorkflowDefinitions;
using Volo.Abp.Data;
using Volo.Abp.EntityFrameworkCore;

namespace ResourceryPlatformWorkflow.Workflow.EntityFrameworkCore;

[ConnectionStringName(ResourceryPlatformWorkflowNames.WorkflowDb)]
public class WorkflowDbContext(DbContextOptions<WorkflowDbContext> options)
    : AbpDbContext<WorkflowDbContext>(options),
        IWorkflowDbContext
{
    public DbSet<Request> Requests { get; set; }
    public DbSet<IncomingCorrespondenceRecord> IncomingCorrespondenceRecords { get; set; }
    public DbSet<CorrespondenceMinuteEntry> CorrespondenceMinuteEntries { get; set; }
    public DbSet<CorrespondenceSubmissionReviewTask> CorrespondenceSubmissionReviewTasks { get; set; }
    public DbSet<Service> Services { get; set; }
    public DbSet<ServiceCenter> ServiceCenters { get; set; }
    public DbSet<ServiceWorkflow> ServiceWorkflows { get; set; }
    public DbSet<ServiceWorkflowStep> ServiceWorkflowSteps { get; set; }
    public DbSet<ServiceWorkflowInstance> ServiceWorkflowInstances { get; set; }
    public DbSet<ServiceWorkflowTask> ServiceWorkflowTasks { get; set; }
    public DbSet<ServiceWorkflowHistory> ServiceWorkflowHistoryEntries { get; set; }
    public DbSet<Meeting> Meetings { get; set; }
    public DbSet<MeetingRequirement> MeetingRequirements { get; set; }
    public DbSet<MeetingItem> MeetingItems { get; set; }
    public DbSet<Transcription> Transcriptions { get; set; }
    public DbSet<TranscriptionDistribution> TranscriptionDistributions { get; set; }
    public DbSet<CatalogueImportBatch> CatalogueImportBatches { get; set; }
    public DbSet<CatalogueImportRow> CatalogueImportRows { get; set; }
    public DbSet<CatalogService> CatalogServices { get; set; }
    public DbSet<LocalizationResource> LocalizationResources { get; set; }
    public DbSet<LocalizationEntry> LocalizationEntries { get; set; }
    public DbSet<ServiceOutcome> ServiceOutcomes { get; set; }
    public DbSet<ServiceDetail> ServiceDetails { get; set; }
    public DbSet<SourceDocument> SourceDocuments { get; set; }
    public DbSet<SourceReference> SourceReferences { get; set; }
    public DbSet<ServiceSourceReference> ServiceSourceReferences { get; set; }
    public DbSet<OutcomeSourceReference> OutcomeSourceReferences { get; set; }
    public DbSet<DetailSourceReference> DetailSourceReferences { get; set; }
    public DbSet<WorkflowDefinition> WorkflowDefinitions { get; set; }
    public DbSet<WorkflowStep> WorkflowDefinitionSteps { get; set; }
    public DbSet<WorkflowTransition> WorkflowTransitions { get; set; }
    public DbSet<WorkflowStepRole> WorkflowStepRoles { get; set; }
    public DbSet<ConditionSet> ConditionSets { get; set; }
    public DbSet<ConditionNode> ConditionNodes { get; set; }
    public DbSet<SlaPolicy> SlaPolicies { get; set; }
    public DbSet<SlaPolicyVersion> SlaPolicyVersions { get; set; }
    public DbSet<SlaRule> SlaRules { get; set; }
    public DbSet<SlaCalendar> SlaCalendars { get; set; }
    public DbSet<SlaCalendarVersion> SlaCalendarVersions { get; set; }
    public DbSet<SlaCalendarWindow> SlaCalendarWindows { get; set; }
    public DbSet<SlaCalendarException> SlaCalendarExceptions { get; set; }
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

         builder.ConfigureWorkflow();
    }
}
