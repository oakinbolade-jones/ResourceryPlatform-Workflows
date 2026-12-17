using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Azure.Core;
using ResourceryPlatformWorkflow.Workflow.CorrespondenceDocumentStorage;

namespace ResourceryPlatformWorkflow.Workflow.CorrespondenceGraphPublishing;

// This result is in-memory only. Neither it nor a successful upload represents a database commit.
internal sealed record CorrespondenceGraphMigrationResult(string SiteId, string DriveId, string FolderId, string ItemId, string ETag, long Length);

/// <summary>Trusted server-side primitive, not an authorization or document metadata boundary.</summary>
internal sealed class CorrespondenceGraphPublisher
{
    private const int ChunkSize = 10 * 320 * 1024;
    private const int MaxResponseBytes = 64 * 1024;
    private static readonly string[] Scopes = ["https://graph.microsoft.com/.default"];
    private readonly ICorrespondenceDocumentStorage _storage;
    private readonly CorrespondenceGraphPublisherOptions _options;
    private readonly TokenCredential _credential;
    private readonly HttpClient _http;

    internal CorrespondenceGraphPublisher(ICorrespondenceDocumentStorage storage, CorrespondenceGraphPublisherOptions options, TokenCredential credential, HttpClient http)
    {
        _storage = storage;
        _options = options;
        _credential = credential;
        _http = http;
        options.Validate();
    }

    internal async Task<CorrespondenceGraphMigrationResult> PublishAsync(Guid applicationTenantId, string key, CancellationToken cancellationToken = default)
    {
        _options.Validate();
        if (applicationTenantId == Guid.Empty || applicationTenantId != Guid.Parse(_options.ApplicationTenantId))
            throw new InvalidOperationException("The configured correspondence tenant does not match.");
        if (key == null || key.Length != 64)
            throw new ArgumentException("Invalid storage key.", nameof(key));
        foreach (var c in key)
            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f')))
                throw new ArgumentException("Invalid storage key.", nameof(key));

        cancellationToken.ThrowIfCancellationRequested();
        await using var source = _storage.OpenRead(key);
        if (!source.CanRead || !source.CanSeek || source.Length <= 0 || source.Length > LocalCorrespondenceStorageOptions.MaximumConfigurableBytes || source.Position != 0)
            throw new InvalidOperationException("Local document stream is not suitable for publishing.");
        var length = source.Length;
        string token;
        try { token = (await _credential.GetTokenAsync(new TokenRequestContext(Scopes), cancellationToken)).Token; }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception) { throw new InvalidOperationException("Graph authentication failed."); }
        if (string.IsNullOrWhiteSpace(token)) throw new InvalidOperationException("Graph authentication failed.");

        var drive = Uri.EscapeDataString(_options.DriveId);
        var folder = Uri.EscapeDataString(_options.FolderId);
        using (var doc = await GraphJsonAsync(HttpMethod.Get, $"https://graph.microsoft.com/v1.0/drives/{drive}?$select=id,driveType,sharepointIds", token, null, cancellationToken))
        {
            var root = doc.RootElement;
            var site = _options.SiteId.Split(',');
            if (Text(root, "id") != _options.DriveId || Text(root, "driveType") != "documentLibrary" ||
                !root.TryGetProperty("sharepointIds", out var ids) ||
                !GuidEquals(Text(ids, "siteId"), site[1]) || !GuidEquals(Text(ids, "webId"), site[2]) ||
                !GuidEquals(Text(ids, "tenantId"), _options.TenantId) ||
                !Uri.TryCreate(Text(ids, "siteUrl"), UriKind.Absolute, out var siteUrl) || siteUrl.Scheme != Uri.UriSchemeHttps ||
                !siteUrl.IsDefaultPort || !string.IsNullOrEmpty(siteUrl.UserInfo) ||
                !string.Equals(siteUrl.IdnHost, site[0], StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Graph drive does not match the configured SharePoint site.");
        }
        using (var doc = await GraphJsonAsync(HttpMethod.Get, $"https://graph.microsoft.com/v1.0/drives/{drive}/items/{folder}?$select=id,folder,parentReference", token, null, cancellationToken))
        {
            var root = doc.RootElement;
            if (Text(root, "id") != _options.FolderId || !Object(root, "folder") ||
                !root.TryGetProperty("parentReference", out var parent) || Text(parent, "driveId") != _options.DriveId)
                throw new InvalidOperationException("Graph folder does not match the configured drive.");
        }

        // Random local key is also the deterministic remote name; never use caller-supplied filenames.
        var body = JsonSerializer.Serialize(new { item = new System.Collections.Generic.Dictionary<string, string> { ["@microsoft.graph.conflictBehavior"] = "fail", ["name"] = key } });
        Uri uploadUri;
        using (var doc = await GraphJsonAsync(HttpMethod.Post, $"https://graph.microsoft.com/v1.0/drives/{drive}/items/{folder}:/{key}:/createUploadSession", token, body, cancellationToken))
        {
            var raw = Text(doc.RootElement, "uploadUrl");
            if (!Uri.TryCreate(raw, UriKind.Absolute, out uploadUri) || uploadUri.Scheme != Uri.UriSchemeHttps ||
                !uploadUri.IsDefaultPort || !string.IsNullOrEmpty(uploadUri.UserInfo) || !string.IsNullOrEmpty(uploadUri.Fragment) ||
                !string.Equals(uploadUri.IdnHost, _options.UploadHost, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Graph returned an untrusted upload endpoint.");
        }

        var buffer = new byte[ChunkSize];
        long offset = 0;
        while (offset < length)
        {
            var count = (int)Math.Min(buffer.Length, length - offset);
            await source.ReadExactlyAsync(buffer.AsMemory(0, count), cancellationToken);
            using var request = new HttpRequestMessage(HttpMethod.Put, uploadUri);
            request.Content = new ByteArrayContent(buffer, 0, count);
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            request.Content.Headers.ContentRange = new ContentRangeHeaderValue(offset, offset + count - 1, length);
            using var response = await SendAsync(request, cancellationToken);
            offset += count;
            if (offset < length)
            {
                if (response.StatusCode != HttpStatusCode.Accepted) throw Failure();
                using var progress = await ReadJsonAsync(response, cancellationToken);
                if (!progress.RootElement.TryGetProperty("nextExpectedRanges", out var ranges) || ranges.ValueKind != JsonValueKind.Array ||
                    ranges.GetArrayLength() != 1 || ranges[0].ValueKind != JsonValueKind.String || ranges[0].GetString() != $"{offset}-")
                    throw new InvalidOperationException("Graph upload progress could not be verified.");
                continue;
            }
            if (response.StatusCode is not (HttpStatusCode.Created or HttpStatusCode.OK)) throw Failure();
            using var result = await ReadJsonAsync(response, cancellationToken);
            var item = result.RootElement;
            var itemId = Text(item, "id");
            var eTag = Text(item, "eTag");
            if (string.IsNullOrWhiteSpace(itemId) || string.IsNullOrWhiteSpace(eTag) || Text(item, "name") != key ||
                !Object(item, "file") || !item.TryGetProperty("size", out var size) || !size.TryGetInt64(out var actual) || actual != length ||
                !item.TryGetProperty("parentReference", out var parent) || Text(parent, "id") != _options.FolderId || Text(parent, "driveId") != _options.DriveId ||
                source.Length != length || source.ReadByte() != -1)
                throw new InvalidOperationException("Graph upload response could not be verified.");
            return new CorrespondenceGraphMigrationResult(_options.SiteId, _options.DriveId, _options.FolderId, itemId, eTag, length);
        }
        throw Failure();
    }

    private async Task<JsonDocument> GraphJsonAsync(HttpMethod method, string uri, string token, string body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, uri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body != null) request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        using var response = await SendAsync(request, ct);
        if (response.StatusCode != HttpStatusCode.OK) throw Failure();
        return await ReadJsonAsync(response, ct);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        try { return await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception) { throw Failure(); }
    }

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            await using var input = await response.Content.ReadAsStreamAsync(ct);
            using var output = new MemoryStream();
            var buffer = new byte[4096];
            int count;
            while ((count = await input.ReadAsync(buffer.AsMemory(), ct)) != 0)
            {
                if (output.Length + count > MaxResponseBytes) throw Failure();
                output.Write(buffer, 0, count);
            }
            output.Position = 0;
            var json = await JsonDocument.ParseAsync(output, cancellationToken: ct);
            if (json.RootElement.ValueKind == JsonValueKind.Object) return json;
            json.Dispose();
            throw Failure();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception) { throw Failure(); }
    }

    private static string Text(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    private static bool Object(JsonElement element, string property) => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.Object;
    private static bool GuidEquals(string first, string second) => Guid.TryParse(first, out var id) && id == Guid.Parse(second);
    private static InvalidOperationException Failure() => new("Graph document publishing failed; remote state may be unknown.");
}