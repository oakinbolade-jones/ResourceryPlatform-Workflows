using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace ResourceryPlatformWorkflow.Workflow.CorrespondenceDocumentStorage;

/// <summary>
/// Opt-in local storage. The root and its ancestors must not be writable by untrusted users.
/// This class does not authenticate callers, associate tenants, or scan content for malware.
/// </summary>
public sealed class LocalCorrespondenceDocumentStorage : ICorrespondenceDocumentStorage
{
    private readonly string _root;
    private readonly string _webRoot;
    private readonly long _maxBytes;

    public LocalCorrespondenceDocumentStorage(LocalCorrespondenceStorageOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _root = NormalizeAbsolutePath(options.RootPath, nameof(options.RootPath));
        _webRoot = NormalizeAbsolutePath(options.WebRootPath, nameof(options.WebRootPath));
        if (Overlaps(_root, _webRoot))
            throw new ArgumentException("The storage root and web root must not overlap.");
        if (options.MaxBytes <= 0 || options.MaxBytes > LocalCorrespondenceStorageOptions.MaximumConfigurableBytes)
            throw new ArgumentOutOfRangeException(nameof(options.MaxBytes));
        _maxBytes = options.MaxBytes;
        ValidateRoot();
    }

    public async Task<StoredCorrespondenceDocument> StoreAsync(Stream content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (!content.CanRead) throw new ArgumentException("Content must be readable.", nameof(content));
        ValidateRoot();
        cancellationToken.ThrowIfCancellationRequested();

        var key = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var temporaryPath = Path.Combine(_root, "." + key + ".tmp");
        var destinationPath = Path.Combine(_root, key);
        var created = false;
        try
        {
            var fileOptions = new FileStreamOptions
            {
                Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None,
                Options = FileOptions.Asynchronous | FileOptions.SequentialScan
            };
            if (!OperatingSystem.IsWindows())
                fileOptions.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;

            long total = 0;
            var header = new byte[8];
            var headerLength = 0;
            string contentType;
            await using (var output = new FileStream(temporaryPath, fileOptions))
            {
                created = true;
                var buffer = new byte[81920];
                int count;
                while ((count = await content.ReadAsync(buffer.AsMemory(), cancellationToken)) != 0)
                {
                    if (count > _maxBytes - total)
                        throw new InvalidDataException("Document exceeds the configured size limit.");
                    var headerBytes = Math.Min(count, header.Length - headerLength);
                    Array.Copy(buffer, 0, header, headerLength, headerBytes);
                    headerLength += headerBytes;
                    await output.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
                    total += count;
                }
                contentType = DetectContentType(header.AsSpan(0, headerLength));
                await output.FlushAsync(cancellationToken);
            }
            cancellationToken.ThrowIfCancellationRequested();
            ValidateRoot();
            File.Move(temporaryPath, destinationPath, overwrite: false);
            created = false;
            return new StoredCorrespondenceDocument(key, total, contentType);
        }
        finally
        {
            if (created) File.Delete(temporaryPath);
        }
    }

    public Stream OpenRead(string key)
    {
        var path = GetPath(key);
        RejectLink(path);
        return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
    }

    public void Delete(string key)
    {
        var path = GetPath(key);
        // Deleting an absent key is idempotent, but never follow a link at the destination.
        if (File.Exists(path)) RejectLink(path);
        File.Delete(path);
    }

    private string GetPath(string key)
    {
        if (key == null || key.Length != 64)
            throw new ArgumentException("Invalid storage key.", nameof(key));
        foreach (var c in key)
            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f')))
                throw new ArgumentException("Invalid storage key.", nameof(key));
        ValidateRoot();
        return Path.Combine(_root, key);
    }

    private void ValidateRoot()
    {
        if (!Directory.Exists(_root))
            throw new DirectoryNotFoundException("The private storage root must already exist.");
        for (var directory = new DirectoryInfo(_root); directory != null; directory = directory.Parent)
            RejectLink(directory.FullName);
        for (var directory = new DirectoryInfo(_webRoot); directory != null; directory = directory.Parent)
            if (directory.Exists) RejectLink(directory.FullName);
        if (!OperatingSystem.IsWindows())
        {
            var mode = File.GetUnixFileMode(_root);
            const UnixFileMode nonOwner = UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute |
                                          UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute;
            if ((mode & nonOwner) != 0)
                throw new UnauthorizedAccessException("The private storage root must not grant group or other access.");
        }
    }

    private static void RejectLink(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Storage paths must not contain symbolic links or reparse points.");
    }

    private static string NormalizeAbsolutePath(string path, string parameter)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) ||
            (OperatingSystem.IsWindows() && path.StartsWith(@"\\", StringComparison.Ordinal)))
            throw new ArgumentException("A fully qualified local path is required.", parameter);
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
    }

    private static bool Overlaps(string first, string second)
    {
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return IsWithin(first, second, comparison) || IsWithin(second, first, comparison);
    }

    private static bool IsWithin(string path, string parent, StringComparison comparison) =>
        path.Equals(parent, comparison) ||
        path.StartsWith(Path.EndsInDirectorySeparator(parent) ? parent : parent + Path.DirectorySeparatorChar, comparison);

    private static string DetectContentType(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith("%PDF-"u8)) return "application/pdf";
        if (header.StartsWith(new byte[] { 0xff, 0xd8, 0xff })) return "image/jpeg";
        if (header.StartsWith(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a })) return "image/png";
        throw new InvalidDataException("Only PDF, JPEG, and PNG signatures are accepted.");
    }
}