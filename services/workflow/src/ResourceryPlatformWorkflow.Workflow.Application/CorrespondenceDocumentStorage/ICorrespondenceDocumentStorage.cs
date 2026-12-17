using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace ResourceryPlatformWorkflow.Workflow.CorrespondenceDocumentStorage;

/// <summary>Internal storage primitive, not an authorization boundary. Keys are not access tokens.</summary>
public interface ICorrespondenceDocumentStorage
{
    Task<StoredCorrespondenceDocument> StoreAsync(Stream content, CancellationToken cancellationToken = default);
    Stream OpenRead(string key);
    void Delete(string key);
}

public sealed record StoredCorrespondenceDocument(string Key, long Length, string ContentType);