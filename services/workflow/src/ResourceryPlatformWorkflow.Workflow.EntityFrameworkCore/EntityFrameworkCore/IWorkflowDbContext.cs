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
public interface IWorkflowDbContext : IEfCoreDbContext
{
    DbSet<Request> Requests { get; }
    DbSet<IncomingCorrespondenceRecord> IncomingCorrespondenceRecords { get; }
    DbSet<CorrespondenceMinuteEntry> CorrespondenceMinuteEntries { get; }
    DbSet<CorrespondenceSubmissionReviewTask> CorrespondenceSubmissionReviewTasks { get; }
    DbSet<Service> Services { get; }
    DbSet<ServiceCenter> ServiceCenters { get; }
    DbSet<ServiceWorkflow> ServiceWorkflows { get; }
    DbSet<ServiceWorkflowStep> ServiceWorkflowSteps { get; }
    DbSet<ServiceWorkflowInstance> ServiceWorkflowInstances { get; }
    DbSet<ServiceWorkflowTask> ServiceWorkflowTasks { get; }
    DbSet<ServiceWorkflowHistory> ServiceWorkflowHistoryEntries { get; }
    DbSet<Meeting> Meetings { get;  }
    DbSet<MeetingRequirement> MeetingRequirements { get; }
    DbSet<MeetingItem> MeetingItems { get;  }
    DbSet<Transcription> Transcriptions { get; }
    DbSet<CatalogueImportBatch> CatalogueImportBatches { get; }
    DbSet<CatalogueImportRow> CatalogueImportRows { get; }
    DbSet<CatalogService> CatalogServices { get; }
    DbSet<LocalizationResource> LocalizationResources { get; }
    DbSet<LocalizationEntry> LocalizationEntries { get; }
    DbSet<ServiceOutcome> ServiceOutcomes { get; }
    DbSet<ServiceDetail> ServiceDetails { get; }
    DbSet<SourceDocument> SourceDocuments { get; }
    DbSet<SourceReference> SourceReferences { get; }
    DbSet<ServiceSourceReference> ServiceSourceReferences { get; }
    DbSet<OutcomeSourceReference> OutcomeSourceReferences { get; }
    DbSet<DetailSourceReference> DetailSourceReferences { get; }
    DbSet<WorkflowDefinition> WorkflowDefinitions { get; }
    DbSet<WorkflowStep> WorkflowDefinitionSteps { get; }
    DbSet<WorkflowTransition> WorkflowTransitions { get; }
    DbSet<WorkflowStepRole> WorkflowStepRoles { get; }
    DbSet<ConditionSet> ConditionSets { get; }
    DbSet<ConditionNode> ConditionNodes { get; }
    DbSet<SlaPolicy> SlaPolicies { get; }
    DbSet<SlaPolicyVersion> SlaPolicyVersions { get; }
    DbSet<SlaRule> SlaRules { get; }
    DbSet<SlaCalendar> SlaCalendars { get; }
    DbSet<SlaCalendarVersion> SlaCalendarVersions { get; }
    DbSet<SlaCalendarWindow> SlaCalendarWindows { get; }
    DbSet<SlaCalendarException> SlaCalendarExceptions { get; }
}
