using System;
using System.Linq;

namespace ResourceryPlatformWorkflow.Workflow.CorrespondenceGraphPublishing;

internal sealed class CorrespondenceGraphPublisherOptions
{
    public bool Enabled { get; set; }
    public string ApplicationTenantId { get; set; }
    public string TenantId { get; set; }
    public string ClientId { get; set; }
    public string ClientSecret { get; set; }
    public string SiteId { get; set; }
    public string DriveId { get; set; }
    public string FolderId { get; set; }
    public string UploadHost { get; set; }

    public void Validate()
    {
        var site = SiteId?.Split(',');
        if (!Enabled || !NonEmptyGuid(ApplicationTenantId) || !NonEmptyGuid(TenantId) || !NonEmptyGuid(ClientId) ||
            string.IsNullOrWhiteSpace(ClientSecret) || ClientSecret.StartsWith("__", StringComparison.Ordinal) ||
            site is not { Length: 3 } || Uri.CheckHostName(site[0]) != UriHostNameType.Dns ||
            !NonEmptyGuid(site[1]) || !NonEmptyGuid(site[2]) ||
            !ValidId(DriveId) || !ValidId(FolderId) ||
            string.IsNullOrWhiteSpace(UploadHost) || Uri.CheckHostName(UploadHost) != UriHostNameType.Dns ||
            !UploadHost.Contains('.', StringComparison.Ordinal) || UploadHost.EndsWith('.'))
            throw new InvalidOperationException("Correspondence Graph publisher configuration is missing or invalid.");
    }

    private static bool NonEmptyGuid(string value) => Guid.TryParse(value, out var id) && id != Guid.Empty;
    private static bool ValidId(string value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 256 &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '!');
}