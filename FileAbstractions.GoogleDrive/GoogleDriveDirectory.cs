using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Google.Apis.Drive.v3;
using Google.Apis.Drive.v3.Data;

namespace FileAbstractions.GoogleDrive;

/// <summary>
/// An implementation of <see cref="IVirtualDirectory"/> backed by Google Drive.
/// </summary>
public class GoogleDriveDirectory : IVirtualDirectory
{
    private readonly GoogleDriveFS googleDriveFS;
    private readonly string relativePath;

    /// <summary>
    /// Creates a new <see cref="GoogleDriveDirectory"/>.
    /// </summary>
    /// <param name="googleDriveFS">The Google Drive filesystem instance.</param>
    /// <param name="relativePath">The relative path of this directory from the <paramref name="googleDriveFS"/> root directory.</param>
    public GoogleDriveDirectory(GoogleDriveFS googleDriveFS, string relativePath)
    {
        this.googleDriveFS = googleDriveFS;
        this.relativePath = relativePath;
    }

    /// <inheritdoc/>
    public IVirtualFile GetChildFile(ReadOnlySpan<char> name)
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc/>
    public IVirtualDirectory GetChildDir(ReadOnlySpan<char> name)
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc/>
    public IVirtualFileOrDirectory GetChild(ReadOnlySpan<char> name)
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc/>
    public Task<IVirtualDirectory> MakeDirAsync(
        ReadOnlySpan<char> name,
        FileAttributes attributes,
        CancellationToken cancellationToken
    )
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<FileEntry> ListChildren([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        string folderId = await googleDriveFS.GetFileIdAsync(relativePath, cancellationToken);
        string? pageToken = null;
        do
        {
            FilesResource.ListRequest request = googleDriveFS.DriveService.Files.List();
            request.Q = $"'{GoogleDriveFS.EscapeDriveQueryStringLiteral(folderId)}' in parents and trashed=false";
            request.Fields = "nextPageToken,files(id,name,mimeType,size,modifiedTime)";
            request.PageToken = pageToken;
            request.PageSize = 500;
            request.Spaces = googleDriveFS.Spaces;

            FileList result = await request.ExecuteAsync(cancellationToken);

            if (result.Files != null)
            {
                foreach (var file in result.Files)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    bool isDirectory = string.Equals(
                        file.MimeType,
                        "application/vnd.google-apps.folder",
                        StringComparison.Ordinal
                    );
                    yield return new FileEntry(
                        file.Name,
                        new FileAttributes()
                        {
                            FileSize = file.Size.HasValue ? (ulong)file.Size.Value : null,
                            IsDirectory = isDirectory,
                            LastModifiedTime = file.ModifiedTimeDateTimeOffset,
                        }
                    );
                }
            }

            pageToken = result.NextPageToken;
        } while (!string.IsNullOrEmpty(pageToken));
    }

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
    public Task<FileSystemAttributes> GetFileSystemAttributesAsync(CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }
}
