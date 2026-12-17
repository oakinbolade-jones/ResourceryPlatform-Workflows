using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Azure.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ResourceryPlatformWorkflow.Workflow.CorrespondenceDocumentStorage;
using Xunit;

namespace ResourceryPlatformWorkflow.Workflow.CorrespondenceGraphPublishing.Tests;

public sealed class CorrespondenceGraphPublisher_Tests
{
    private const string Key = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string AppTenant = "11111111-1111-1111-1111-111111111111";
    private const string Tenant = "22222222-2222-2222-2222-222222222222";
    private const string Client = "33333333-3333-3333-3333-333333333333";
    private const string Site = "44444444-4444-4444-4444-444444444444";
    private const string Web = "55555555-5555-5555-5555-555555555555";
    private readonly MemoryStorage _storage = new();
    private readonly FakeCredential _credential = new();

    [Fact]
    public async Task Publishes_in_bounded_chunks_without_deleting_local_copy_or_sending_token_to_upload_host()
    {
        _storage.Bytes = new byte[3_276_800 + 42];
        var handler = new FakeHandler();
        using var http = new HttpClient(handler);
        var result = await new CorrespondenceGraphPublisher(_storage, Options(), _credential, http).PublishAsync(Guid.Parse(AppTenant), Key);
        Assert.Equal("item-id", result.ItemId);
        Assert.Equal(_storage.Bytes.Length, result.Length);
        Assert.Equal(0, _storage.Deletes);
        Assert.Equal(5, handler.Calls);
        Assert.Equal(1, _credential.Calls);
        Assert.Equal(_storage.Bytes.Length, handler.Uploaded);
        Assert.True(_storage.Disposed);
    }

    [Fact]
    public void Registration_is_explicit_and_fails_closed()
    {
        var services = new ServiceCollection();
        Assert.DoesNotContain(services, d => d.ServiceType == typeof(CorrespondenceGraphPublisher));
        Assert.Throws<InvalidOperationException>(() => services.AddCorrespondenceGraphPublisher(new ConfigurationBuilder().Build()));
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string>
        {
            ["CorrespondenceGraphPublisher:Enabled"] = "true",
            ["CorrespondenceGraphPublisher:ApplicationTenantId"] = AppTenant,
            ["CorrespondenceGraphPublisher:TenantId"] = Tenant,
            ["CorrespondenceGraphPublisher:ClientId"] = Client,
            ["CorrespondenceGraphPublisher:ClientSecret"] = "test-secret",
            ["CorrespondenceGraphPublisher:SiteId"] = $"example.sharepoint.com,{Site},{Web}",
            ["CorrespondenceGraphPublisher:DriveId"] = "drive-id",
            ["CorrespondenceGraphPublisher:FolderId"] = "folder-id",
            ["CorrespondenceGraphPublisher:UploadHost"] = "upload.example.com"
        }).Build();
        services.AddSingleton<ICorrespondenceDocumentStorage>(_storage);
        services.AddCorrespondenceGraphPublisher(config);
        using var provider = services.BuildServiceProvider();
        Assert.NotNull(provider.GetRequiredService<CorrespondenceGraphPublisher>());
        Assert.DoesNotContain(services, d => d.ServiceType.Name == "ISharePointDocumentPublisher");
    }

    [Theory]
    [InlineData("wrong-tenant")]
    [InlineData("wrong-site")]
    [InlineData("wrong-host")]
    [InlineData("wrong-folder")]
    [InlineData("upload-redirect")]
    [InlineData("conflict")]
    [InlineData("final-conflict")]
    [InlineData("bad-progress")]
    [InlineData("bad-result")]
    [InlineData("wrong-parent")]
    [InlineData("missing-etag")]
    [InlineData("malformed-json")]
    [InlineData("transport")]
    public async Task Remote_failures_never_claim_success_or_delete_local_copy(string scenario)
    {
        _storage.Bytes = new byte[3_276_800 + 42];
        var handler = new FakeHandler { Scenario = scenario };
        using var http = new HttpClient(handler);
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => new CorrespondenceGraphPublisher(_storage, Options(), _credential, http).PublishAsync(Guid.Parse(AppTenant), Key));
        Assert.DoesNotContain("secret", exception.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("upload.example.com", exception.ToString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(0, _storage.Deletes);
        Assert.True(_storage.Disposed);
    }

    [Fact]
    public async Task Rejects_bad_inputs_and_application_tenant_before_token_or_http()
    {
        var handler = new FakeHandler();
        using var http = new HttpClient(handler);
        var publisher = new CorrespondenceGraphPublisher(_storage, Options(), _credential, http);
        await Assert.ThrowsAsync<InvalidOperationException>(() => publisher.PublishAsync(Guid.NewGuid(), Key));
        await Assert.ThrowsAsync<ArgumentException>(() => publisher.PublishAsync(Guid.Parse(AppTenant), "../bad"));
        Assert.Equal(0, _credential.Calls);
        Assert.Equal(0, handler.Calls);
        Assert.Equal(0, _storage.Opens);
    }

    [Fact]
    public async Task Cancellation_and_token_failure_retain_local_file_and_do_not_leak_details()
    {
        using var http = new HttpClient(new FakeHandler());
        _credential.Fail = true;
        var publisher = new CorrespondenceGraphPublisher(_storage, Options(), _credential, http);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => publisher.PublishAsync(Guid.Parse(AppTenant), Key));
        Assert.DoesNotContain("secret", ex.ToString(), StringComparison.OrdinalIgnoreCase);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => publisher.PublishAsync(Guid.Parse(AppTenant), Key, cancelled.Token));
        Assert.Equal(0, _storage.Deletes);
    }

    [Fact]
    public async Task Publishes_from_real_local_storage_and_retains_readable_copy()
    {
        var parent = Path.Combine(Path.GetTempPath(), "graph-publisher-" + Guid.NewGuid().ToString("N"));
        var root = Path.Combine(parent, "private");
        Directory.CreateDirectory(root);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        try
        {
            var storage = new LocalCorrespondenceDocumentStorage(new LocalCorrespondenceStorageOptions { RootPath = root, WebRootPath = Path.Combine(parent, "web") });
            var stored = await storage.StoreAsync(new MemoryStream("%PDF-test"u8.ToArray()));
            var handler = new FakeHandler { ExpectedKey = stored.Key };
            using var http = new HttpClient(handler);
            var result = await new CorrespondenceGraphPublisher(storage, Options(), _credential, http).PublishAsync(Guid.Parse(AppTenant), stored.Key);
            Assert.Equal(stored.Length, result.Length);
            using var local = storage.OpenRead(stored.Key);
            using var copy = new MemoryStream();
            await local.CopyToAsync(copy);
            Assert.Equal("%PDF-test"u8.ToArray(), copy.ToArray());
        }
        finally { Directory.Delete(parent, true); }
    }

    private static CorrespondenceGraphPublisherOptions Options() => new()
    {
        Enabled = true, ApplicationTenantId = AppTenant, TenantId = Tenant, ClientId = Client, ClientSecret = "test-secret",
        SiteId = $"example.sharepoint.com,{Site},{Web}", DriveId = "drive-id", FolderId = "folder-id", UploadHost = "upload.example.com"
    };

    private sealed class FakeHandler : HttpMessageHandler
    {
        public int Calls;
        public long Uploaded;
        public string Scenario;
        public string ExpectedKey = Key;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            if (Scenario == "transport") throw new HttpRequestException("secret upload.example.com");
            if (Calls <= 3) Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            else Assert.Null(request.Headers.Authorization);
            if (Calls == 1)
            {
                Assert.Contains("/drives/drive-id", request.RequestUri.AbsoluteUri);
                return Json(new { id = "drive-id", driveType = "documentLibrary", sharepointIds = new { siteId = Scenario == "wrong-site" ? AppTenant : Site, webId = Web, tenantId = Scenario == "wrong-tenant" ? AppTenant : Tenant, siteUrl = "https://example.sharepoint.com/sites/test" } });
            }
            if (Calls == 2) return Json(new { id = Scenario == "wrong-folder" ? "other" : "folder-id", folder = new { }, parentReference = new { driveId = "drive-id" } });
            if (Calls == 3)
            {
                Assert.Equal(HttpMethod.Post, request.Method);
                Assert.Contains("\"@microsoft.graph.conflictBehavior\":\"fail\"", await request.Content.ReadAsStringAsync(cancellationToken));
                if (Scenario == "conflict") return new HttpResponseMessage(HttpStatusCode.Conflict);
                if (Scenario == "malformed-json") return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{") };
                return Json(new { uploadUrl = Scenario == "wrong-host" ? "https://evil.example.com/path?secret=1" : "https://upload.example.com/path?secret=1" });
            }
            if (Scenario == "upload-redirect") return new HttpResponseMessage(HttpStatusCode.Redirect);
            var bytes = await request.Content.ReadAsByteArrayAsync(cancellationToken);
            var range = request.Content.Headers.ContentRange;
            Assert.Equal(Uploaded, range.From);
            Uploaded += bytes.Length;
            if (Uploaded < range.Length)
                return Json(new { nextExpectedRanges = new[] { Scenario == "bad-progress" ? "0-" : $"{Uploaded}-" } }, HttpStatusCode.Accepted);
            if (Scenario == "final-conflict") return new HttpResponseMessage(HttpStatusCode.Conflict);
            return Json(new { id = "item-id", eTag = Scenario == "missing-etag" ? null : "etag", name = ExpectedKey, size = Scenario == "bad-result" ? 1 : Uploaded, file = new { }, parentReference = new { id = Scenario == "wrong-parent" ? "other" : "folder-id", driveId = "drive-id" } }, HttpStatusCode.Created);
        }
        private static HttpResponseMessage Json(object value, HttpStatusCode status = HttpStatusCode.OK) => new(status) { Content = new StringContent(JsonSerializer.Serialize(value), Encoding.UTF8, "application/json") };
    }

    private sealed class FakeCredential : TokenCredential
    {
        public int Calls;
        public bool Fail;
        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) => throw new NotSupportedException();
        public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken)
        {
            Calls++;
            Assert.Equal("https://graph.microsoft.com/.default", Assert.Single(requestContext.Scopes));
            if (Fail) throw new Exception("secret");
            return ValueTask.FromResult(new AccessToken("token", DateTimeOffset.UtcNow.AddMinutes(5)));
        }
    }

    private sealed class MemoryStorage : ICorrespondenceDocumentStorage
    {
        public byte[] Bytes = "%PDF-test"u8.ToArray();
        public int Opens, Deletes;
        public bool Disposed;
        public Stream OpenRead(string key) { Opens++; return new TrackedStream(Bytes, () => Disposed = true); }
        public void Delete(string key) => Deletes++;
        public Task<StoredCorrespondenceDocument> StoreAsync(Stream content, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class TrackedStream(byte[] bytes, Action onDispose) : MemoryStream(bytes)
    {
        protected override void Dispose(bool disposing) { if (disposing) onDispose(); base.Dispose(disposing); }
        public override ValueTask DisposeAsync() { onDispose(); return base.DisposeAsync(); }
    }
}