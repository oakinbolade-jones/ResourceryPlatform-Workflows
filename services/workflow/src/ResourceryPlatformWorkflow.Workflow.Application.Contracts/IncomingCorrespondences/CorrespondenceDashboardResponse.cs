using System;
using System.Collections.Generic;

namespace ResourceryPlatformWorkflow.Workflow.IncomingCorrespondences;

/// <summary>One submitted correspondence and its existing initial review work item.</summary>
public sealed record CorrespondenceDashboardItem(
    Guid Id, Guid RequestId, string Title, DateTime CreationTime, Guid? RequesterUserId, long Revision);

/// <summary>A bounded page of incoming-correspondence review work items.</summary>
public sealed record CorrespondenceDashboardResponse(
    int SkipCount, bool HasMore, IReadOnlyList<CorrespondenceDashboardItem> Items);