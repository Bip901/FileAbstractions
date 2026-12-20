using System;
using System.Threading;
using System.Threading.Tasks;
using Google.Apis.Drive.v3;
using Google.Apis.Drive.v3.Data;

namespace FileAbstractions.GoogleDrive;

/// <summary>
/// An implementation of <see cref="IVirtualFileOrDirectory"/> backed by Google Drive.
/// </summary>
/// <remarks>
/// Direct instances represent an item whose type, file or directory, has not been determined.
/// Prefer <see cref="GoogleDriveFile"/> or <see cref="GoogleDriveDirectory"/> when the type is known.
/// </remarks>
/// <param name="googleDriveFS">The Google Drive filesystem instance.</param>
/// <param name="relativePath">The relative path of this item from the <paramref name="googleDriveFS"/> root directory.</param>
public class GoogleDriveFileOrDirectory(GoogleDriveFS googleDriveFS, string relativePath)
    : IMovable,
        IVirtualFileOrDirectory
{
    /// <summary>
    /// The Google Drive filesystem instance this belongs to.
    /// </summary>
    public GoogleDriveFS FileSystem { get; } = googleDriveFS;

    /// <summary>
    /// The relative path of this item from <see cref="GoogleDriveFS.RootDirectoryId"/>.
    /// </summary>
    public string RelativePath { get; protected set; } = relativePath;

    /// <summary>
    /// The name of this item, or an empty string for the root directory.
    /// </summary>
    public string Name => PathParser.GetFileName(RelativePath).ToString();

    /// <inheritdoc/>
    public Task RenameAsync(string newName, bool allowOverwrite, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc/>
    public Task MoveToAsync(
        IVirtualDirectory newParent,
        string newName,
        bool allowOverwrite,
        CancellationToken cancellationToken
    )
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc/>
    public Task DeleteAsync(CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc/>
    public Task<FileAttributes> GetAttributesAsync(CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc/>
    public Task SetAttributesAsync(FileAttributes attributes, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc/>
    public async Task<FileSystemAttributes> GetFileSystemAttributesAsync(CancellationToken cancellationToken)
    {
        AboutResource.GetRequest request = FileSystem.DriveService.About.Get();
        request.Fields = "storageQuota(limit,usage,usageInDrive)";
        About about = await request.ExecuteAsync(cancellationToken).ConfigureAwait(false);

        About.StorageQuotaData quota = about.StorageQuota;
        if (quota is null)
        {
            return new FileSystemAttributes();
        }
        if (quota.Limit is not long limit)
        {
            limit = long.MaxValue;
        }
        long driveUsage = quota.UsageInDrive.GetValueOrDefault();
        long totalUsage = quota.Usage.GetValueOrDefault();
        long totalFreeSpace = Math.Max(0, limit - driveUsage);
        long availableFreeSpace = Math.Clamp(limit - totalUsage, 0, totalFreeSpace);
        return new FileSystemAttributes()
        {
            TotalSize = limit,
            TotalFreeSpace = totalFreeSpace,
            AvailableFreeSpace = availableFreeSpace,
        };
    }

    /// <exception cref="ArgumentException">The name was invalid.</exception>
    public static void SanitizeName(ReadOnlySpan<char> name)
    {
        if (name.IsEmpty)
        {
            throw new ArgumentException("Name cannot be empty.", nameof(name));
        }
        if (name.Contains('\0'))
        {
            throw new ArgumentException("Name must not contain a null byte.", nameof(name));
        }
        // Google Drive allows '.', '..', and backslashes in names. Only '/' conflicts
        // with the FileAbstractions path format, so that's the only name we reject here.
        if (name.Contains(PathParser.DIRECTORY_SEPARATOR_CHAR))
        {
            throw new ArgumentException("Name must not contain a directory separator.", nameof(name));
        }
    }
}
