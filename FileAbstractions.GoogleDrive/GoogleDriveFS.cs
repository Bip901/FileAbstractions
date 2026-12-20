using System;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Google.Apis.Drive.v3;
using Google.Apis.Drive.v3.Data;

namespace FileAbstractions.GoogleDrive;

/// <summary>
/// An instance of a Google Drive FileSystem shared by all files and directories within it.
/// </summary>
public sealed class GoogleDriveFS : IDisposable
{
    /// <summary>
    /// An alias for the My Drive root directory ID.
    /// </summary>
    public const string MyDriveRootDirectoryId = "root";

    /// <summary>
    /// The space name of My Drive.
    /// </summary>
    public const string MyDriveSpace = "drive";

    /// <summary>
    /// The MIME type used by Google Drive folders.
    /// </summary>
    public const string FolderMimeType = "application/vnd.google-apps.folder";

    /// <summary>
    /// The underlying drive service. This is thread-safe.
    /// </summary>
    public DriveService DriveService { get; }

    /// <summary>
    /// The ID of the root directory.
    /// </summary>
    public string RootDirectoryId { get; }

    /// <summary>
    /// The spaces this <see cref="GoogleDriveFS"/> instance operates on.
    /// See <see cref="FilesResource.ListRequest.Spaces"/>.
    /// </summary>
    public string Spaces { get; }

    /// <summary>
    /// Maps relative paths from this filesystem's root to their IDs, where an empty string is the root directory.
    /// </summary>
    private readonly IdCache idCache;
    private readonly Lock idCacheLock = new();

    /// <summary>
    /// Creates a new <see cref="GoogleDriveFS"/> instance with the specified <see cref="DriveService"/>.
    /// </summary>
    public GoogleDriveFS(
        DriveService driveService,
        string rootDirectoryId = MyDriveRootDirectoryId,
        string spaces = MyDriveSpace,
        int idCacheCapacity = 100,
        double idCacheTTL = double.PositiveInfinity
    )
    {
        DriveService = driveService;
        RootDirectoryId = rootDirectoryId;
        Spaces = spaces;
        idCache = new(idCacheCapacity, idCacheTTL);
    }

    /// <summary>
    /// Returns the file/folder ID of the file or folder denoted by the given path.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="relativePath"/> is not a valid relative path.</exception>
    /// <exception cref="FileNotFoundException"/>
    /// <exception cref="OperationCanceledException"/>
    public Task<string> GetFileIdAsync(string relativePath, CancellationToken cancellationToken)
    {
        if (PathParser.IsAbsolute(relativePath))
        {
            throw new ArgumentException("Path must be relative, not absolute.", nameof(relativePath));
        }
        return GetFileIdInternalAsync(relativePath, cancellationToken);
    }

    private async Task<string> GetFileIdInternalAsync(string relativePath, CancellationToken cancellationToken)
    {
        if (relativePath.Length == 0)
        {
            return RootDirectoryId;
        }
        if (TryGetCachedId(relativePath, out string? cachedId))
        {
            return cachedId;
        }
        string parentPath = PathParser
            .GetParentDirectory(relativePath, out ReadOnlySpan<char> fileName, allowTrailingSeparator: false)
            .ToString();
        string name = fileName.ToString();
        string parentId = await GetFileIdInternalAsync(parentPath, cancellationToken).ConfigureAwait(false);
        string id =
            await FindChildIdAsync(parentId, name, cancellationToken).ConfigureAwait(false)
            ?? throw new FileNotFoundException(
                $"File or folder '{relativePath}' was not found in Google Drive.",
                relativePath
            );

        PutIdInCache(relativePath, id);
        return id;
    }

    /// <summary>
    /// Returns the ID of the newest-created child named <paramref name="name"/> under <paramref name="parentId"/>, or <see langword="null"/> if none exists.
    /// </summary>
    /// <exception cref="OperationCanceledException"/>
    private async Task<string?> FindChildIdAsync(string parentId, string name, CancellationToken cancellationToken)
    {
        FilesResource.ListRequest request = DriveService.Files.List();
        request.Q =
            $"'{EscapeDriveQueryStringLiteral(parentId)}' in parents and name='{EscapeDriveQueryStringLiteral(name)}' and trashed=false";
        request.Fields = "files(id)";
        request.OrderBy = "createdTime desc";
        request.PageSize = 1;
        request.Spaces = Spaces;

        FileList result = await request.ExecuteAsync(cancellationToken).ConfigureAwait(false);
        if (result.Files is null || result.Files.Count == 0)
        {
            return null;
        }
        return result.Files[0].Id;
    }

    internal bool TryGetCachedId(string relativePath, [NotNullWhen(true)] out string? id)
    {
        lock (idCacheLock)
        {
            if (idCache.TryGetValue(relativePath, out LRUCache<string, string>.Entry? entry))
            {
                id = entry.value;
                return true;
            }
        }
        id = null;
        return false;
    }

    /// <param name="relativePath">The relative path of the entry to insert.</param>
    /// <param name="id">The cached file id.</param>
    /// <param name="startTimestamp">The <see cref="Stopwatch.GetTimestamp()"/> when the entry was obtained, or 0 to set it to the current time.</param>
    internal void PutIdInCache(string relativePath, string id, long startTimestamp = 0)
    {
        lock (idCacheLock)
        {
            idCache.Set(relativePath, id, startTimestamp);
        }
    }

    /// <summary>
    /// Escapes a value for use inside a single-quoted Drive query string literal.
    /// </summary>
    internal static string EscapeDriveQueryStringLiteral(string value)
    {
        return value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "\\'", StringComparison.Ordinal);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        DriveService.Dispose();
    }
}
