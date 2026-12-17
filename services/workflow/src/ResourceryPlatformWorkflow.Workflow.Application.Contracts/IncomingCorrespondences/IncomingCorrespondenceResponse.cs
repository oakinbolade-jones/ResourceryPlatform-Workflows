using System;
using System.Collections.Generic;

namespace ResourceryPlatformWorkflow.Workflow.IncomingCorrespondences;

/// <summary>A page of recorded instructions for an incoming correspondence request.</summary>
/// <remarks>Entries are audit records, not signatures or evidence of approval or delivery.</remarks>
public sealed record IncomingCorrespondenceResponse(
    Guid Id,
    Guid RequestId,
    int SkipCount,
    bool HasMore,
    IReadOnlyList<CorrespondenceMinuteResponse> Minutes);

/// <summary>A recorded instruction, without any signature or authorship attestation.</summary>
public sealed record CorrespondenceMinuteResponse(Guid Id, string Text);

/// <summary>Identifies an accessible correspondence record for the given request, without implying approval.</summary>
public sealed record IncomingCorrespondenceDiscoveryResponse(Guid Id, Guid RequestId);

/// <summary>An unassigned review work item created with a submission; it is not an approval or a handoff.</summary>
public sealed record CorrespondenceSubmissionReviewTaskResponse(Guid Id, Guid CorrespondenceId, long Revision);