using System;
using System.ComponentModel.DataAnnotations;

namespace ResourceryPlatformWorkflow.Workflow.IncomingCorrespondences;

/// <summary>Creates a new, tenant-owned correspondence submission without attaching documents.</summary>
public sealed record SubmitIncomingCorrespondenceRequest
{
    /// <summary>A unique client-generated UUID retained for retries; it becomes the request and record ID.</summary>
    public Guid SubmissionId { get; init; }
    /// <summary>The selected service ID; its business mapping is not verified by this operation.</summary>
    public Guid ServiceId { get; init; }
    /// <summary>Subject of the correspondence.</summary>
    [Required, MaxLength(256)]
    public string Title { get; init; }
    /// <summary>Optional description.</summary>
    [MaxLength(2048)]
    public string Description { get; init; }
}