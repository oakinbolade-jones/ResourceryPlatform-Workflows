namespace ResourceryPlatformWorkflow.Workflow.CorrespondenceDocumentStorage;

/// <summary>Explicitly supplied by a trusted host; no storage root is enabled by default.</summary>
public sealed class LocalCorrespondenceStorageOptions
{
    public const long DefaultMaxBytes = 25L * 1024 * 1024;
    public const long MaximumConfigurableBytes = 256L * 1024 * 1024;

    public string RootPath { get; set; }
    // Must be the host's actual web root, including its configured custom location.
    public string WebRootPath { get; set; }
    public long MaxBytes { get; set; } = DefaultMaxBytes;
}