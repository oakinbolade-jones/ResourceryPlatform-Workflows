using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ResourceryPlatformWorkflow.Workflow.CorrespondenceDocumentStorage.Tests;

public sealed class LocalCorrespondenceDocumentStorage_Tests : IDisposable
{
    private readonly string _parent = Path.Combine(Path.GetTempPath(), "correspondence-storage-tests-" + Guid.NewGuid().ToString("N"));
    private readonly string _root;
    private readonly string _webRoot;

    public LocalCorrespondenceDocumentStorage_Tests()
    {
        _root = Path.Combine(_parent, "private");
        _webRoot = Path.Combine(_parent, "wwwroot");
        Directory.CreateDirectory(_root);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(_root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    [Theory]
    [InlineData("%PDF-test", "application/pdf")]
    [InlineData("/9j/AA==", "image/jpeg")]
    [InlineData("iVBORw0KGgo=", "image/png")]
    public async Task Store_read_delete_roundtrip_with_detected_content_type(string input, string expectedType)
    {
        var bytes = input.StartsWith("%PDF-", StringComparison.Ordinal) ? Encoding.ASCII.GetBytes(input) : Convert.FromBase64String(input);
        var storage = Create();
        using var source = new MemoryStream(bytes);
        var stored = await storage.StoreAsync(source);
        Assert.True(source.CanRead);
        Assert.Matches("^[0-9a-f]{64}$", stored.Key);
        Assert.Equal(bytes.Length, stored.Length);
        Assert.Equal(expectedType, stored.ContentType);
        Assert.Equal(new[] { stored.Key }, Directory.GetFiles(_root).Select(Path.GetFileName));
        using (var read = storage.OpenRead(stored.Key))
        using (var copy = new MemoryStream())
        {
            await read.CopyToAsync(copy);
            Assert.Equal(bytes, copy.ToArray());
        }
        storage.Delete(stored.Key);
        storage.Delete(stored.Key);
        Assert.Empty(Directory.GetFiles(_root));
    }

    [Fact]
    public async Task Random_keys_are_distinct_for_identical_files()
    {
        var storage = Create();
        var a = await storage.StoreAsync(new MemoryStream("%PDF-test"u8.ToArray()));
        var b = await storage.StoreAsync(new MemoryStream("%PDF-test"u8.ToArray()));
        Assert.NotEqual(a.Key, b.Key);
        Assert.Equal(2, Directory.GetFiles(_root).Length);
    }

    [Fact]
    public async Task Enforces_actual_bytes_from_nonseekable_chunked_stream_including_exact_limit()
    {
        var storage = Create(8);
        using var exact = new ChunkedStream("%PDF-123"u8.ToArray());
        Assert.Equal(8, (await storage.StoreAsync(exact)).Length);
        using var oversized = new ChunkedStream("%PDF-1234"u8.ToArray());
        await Assert.ThrowsAsync<InvalidDataException>(() => storage.StoreAsync(oversized));
        Assert.Single(Directory.GetFiles(_root));
        Assert.DoesNotContain(Directory.GetFiles(_root), p => p.EndsWith(".tmp", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("")]
    [InlineData("%PDF")]
    [InlineData("not a document")]
    public async Task Rejects_empty_truncated_and_unrecognized_content_and_cleans_up(string value)
    {
        await Assert.ThrowsAsync<InvalidDataException>(() => Create().StoreAsync(new ChunkedStream(Encoding.UTF8.GetBytes(value))));
        Assert.Empty(Directory.GetFiles(_root));
    }

    [Fact]
    public async Task Read_failure_and_cancellation_remove_partial_file()
    {
        var storage = Create();
        using var failing = new ChunkedStream("%PDF-more data"u8.ToArray(), failAfterFirstRead: true);
        await Assert.ThrowsAsync<IOException>(() => storage.StoreAsync(failing));
        Assert.Empty(Directory.GetFiles(_root));
        using var cancellation = new CancellationTokenSource();
        using var cancelling = new ChunkedStream("%PDF-more data"u8.ToArray(), onSecondRead: cancellation.Cancel);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => storage.StoreAsync(cancelling, cancellation.Token));
        Assert.Empty(Directory.GetFiles(_root));
    }

    [Theory]
    [InlineData("../outside")]
    [InlineData("../../../../etc/passwd")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa/")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("")]
    public void Keys_cannot_escape_or_name_arbitrary_files(string key)
    {
        var storage = Create();
        Assert.Throws<ArgumentException>(() => storage.OpenRead(key));
        Assert.Throws<ArgumentException>(() => storage.Delete(key));
    }

    [Fact]
    public void Configuration_requires_existing_private_root_nonoverlap_and_safe_limit()
    {
        Assert.Throws<ArgumentException>(() => new LocalCorrespondenceDocumentStorage(new() { RootPath = "relative", WebRootPath = _webRoot }));
        Assert.Throws<ArgumentException>(() => new LocalCorrespondenceDocumentStorage(new() { RootPath = _root, WebRootPath = _root }));
        Assert.Throws<ArgumentException>(() => new LocalCorrespondenceDocumentStorage(new() { RootPath = _root, WebRootPath = Path.Combine(_root, "site") }));
        Assert.Throws<ArgumentException>(() => new LocalCorrespondenceDocumentStorage(new() { RootPath = _root, WebRootPath = _parent }));
        Assert.Throws<DirectoryNotFoundException>(() => new LocalCorrespondenceDocumentStorage(new() { RootPath = Path.Combine(_parent, "missing"), WebRootPath = _webRoot }));
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(LocalCorrespondenceStorageOptions.MaximumConfigurableBytes + 1));
    }

    [Fact]
    public async Task Opt_in_registration_binds_configured_limit()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string>
        {
            ["CorrespondenceStorage:RootPath"] = _root,
            ["CorrespondenceStorage:MaxBytes"] = "5"
        }).Build();
        using var provider = new ServiceCollection().AddLocalCorrespondenceDocumentStorage(configuration, _webRoot).BuildServiceProvider();
        var storage = provider.GetRequiredService<ICorrespondenceDocumentStorage>();
        Assert.Equal(5, (await storage.StoreAsync(new MemoryStream("%PDF-"u8.ToArray()))).Length);
        await Assert.ThrowsAsync<InvalidDataException>(() => storage.StoreAsync(new MemoryStream("%PDF-6"u8.ToArray())));
        Assert.Single(Directory.GetFiles(_root));
    }

    [Fact]
    public void Unix_root_with_group_access_is_rejected()
    {
        if (OperatingSystem.IsWindows()) return;
        File.SetUnixFileMode(_root, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead);
        Assert.Throws<UnauthorizedAccessException>(() => Create());
    }

    [Fact]
    public async Task Unix_files_are_created_with_owner_only_permissions()
    {
        if (OperatingSystem.IsWindows()) return;
        var stored = await Create().StoreAsync(new MemoryStream("%PDF-test"u8.ToArray()));
        var mode = File.GetUnixFileMode(Path.Combine(_root, stored.Key));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, mode & (UnixFileMode)0x1ff);
    }

    [Fact]
    public void Unix_symlink_root_and_file_are_rejected()
    {
        if (OperatingSystem.IsWindows()) return; // Windows symlink creation often needs elevation.
        var link = Path.Combine(_parent, "link");
        Directory.CreateSymbolicLink(link, _root);
        Assert.Throws<IOException>(() => new LocalCorrespondenceDocumentStorage(new() { RootPath = link, WebRootPath = _webRoot }));
        var key = new string('a', 64);
        var target = Path.Combine(_parent, "outside");
        File.WriteAllText(target, "outside");
        File.CreateSymbolicLink(Path.Combine(_root, key), target);
        var storage = Create();
        Assert.Throws<IOException>(() => storage.OpenRead(key));
        Assert.Throws<IOException>(() => storage.Delete(key));
        Assert.Equal("outside", File.ReadAllText(target));
    }

    private LocalCorrespondenceDocumentStorage Create(long maxBytes = LocalCorrespondenceStorageOptions.DefaultMaxBytes) =>
        new(new LocalCorrespondenceStorageOptions { RootPath = _root, WebRootPath = _webRoot, MaxBytes = maxBytes });

    public void Dispose() => Directory.Delete(_parent, recursive: true);

    private sealed class ChunkedStream : Stream
    {
        private readonly byte[] _data;
        private readonly bool _failAfterFirstRead;
        private readonly Action _onSecondRead;
        private int _position;
        private bool _read;

        public ChunkedStream(byte[] data, bool failAfterFirstRead = false, Action onSecondRead = null)
        {
            _data = data;
            _failAfterFirstRead = failAfterFirstRead;
            _onSecondRead = onSecondRead;
        }
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_read && _failAfterFirstRead) throw new IOException("Simulated read failure");
            if (_read) _onSecondRead?.Invoke();
            cancellationToken.ThrowIfCancellationRequested();
            var count = Math.Min(3, _data.Length - _position);
            _data.AsMemory(_position, count).CopyTo(buffer);
            _position += count;
            _read = true;
            return ValueTask.FromResult(count);
        }
        public override void Flush() => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}