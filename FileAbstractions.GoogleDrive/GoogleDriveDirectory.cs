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
    public IAsyncEnumerable<FileEntry> ListChildren(CancellationToken cancellationToken)
    {
        return (IAsyncEnumerable<FileEntry>)
            ListChildren_Internal(emitPageIndicators: false, cancellationToken: cancellationToken);
    }

    /// <inheritdoc/>
    public IAsyncEnumerable<FileEntry?> ListChildren_WithPageIndicators(CancellationToken cancellationToken)
    {
        return ListChildren_Internal(emitPageIndicators: true, cancellationToken: cancellationToken);
    }

    private async IAsyncEnumerable<FileEntry?> ListChildren_Internal(
        bool emitPageIndicators,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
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
            pageToken = result.NextPageToken;

            if (result.Files is not null)
            {
                foreach (File file in result.Files)
                {
                    bool isDirectory = string.Equals(
                        file.MimeType,
                        GoogleDriveFS.FolderMimeType,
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
            if (string.IsNullOrEmpty(pageToken))
            {
                break;
            }
            if (emitPageIndicators)
            {
                yield return null;
            }
        } while (true);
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
