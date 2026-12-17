using System;
using System.Collections.Generic;

namespace ResourceryPlatformWorkflow.Workflow.IncomingCorrespondences;

/// <summary>One correspondence visible to its authenticated tenant creator.</summary>
public sealed record IncomingCorrespondenceListItem(Guid Id, Guid RequestId, string Title, DateTime CreationTime);

/// <summary>A bounded page of the creator's correspondence records.</summary>
public sealed record IncomingCorrespondenceListResponse(int SkipCount, bool HasMore, IReadOnlyList<IncomingCorrespondenceListItem> Items);