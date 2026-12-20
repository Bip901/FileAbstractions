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
public class GoogleDriveDirectory : GoogleDriveFileOrDirectory, IVirtualDirectory
{
    /// <summary>
    /// Creates a new <see cref="GoogleDriveDirectory"/>.
    /// </summary>
    /// <param name="googleDriveFS">The Google Drive filesystem instance.</param>
    /// <param name="relativePath">The relative path of this directory from the <paramref name="googleDriveFS"/> root directory.</param>
    public GoogleDriveDirectory(GoogleDriveFS googleDriveFS, string relativePath)
        : base(googleDriveFS, relativePath) { }

    /// <inheritdoc/>
    public IVirtualFile GetChildFile(ReadOnlySpan<char> name)
    {
        SanitizeName(name);
        return NewFile(JoinRelativePath(name.ToString()));
    }

    /// <inheritdoc/>
    public IVirtualDirectory GetChildDir(ReadOnlySpan<char> name)
    {
        SanitizeName(name);
        return NewDir(JoinRelativePath(name.ToString()));
    }

    /// <inheritdoc/>
    public IVirtualFileOrDirectory GetChild(ReadOnlySpan<char> name)
    {
        SanitizeName(name);
        return new GoogleDriveFileOrDirectory(FileSystem, JoinRelativePath(name.ToString()));
    }

    /// <inheritdoc/>
    public Task<IVirtualDirectory> MakeDirAsync(
        ReadOnlySpan<char> name,
        FileAttributes attributes,
        CancellationToken cancellationToken
    )
    {
        SanitizeName(name);
        return MakeDirInternalAsync(name.ToString(), attributes, cancellationToken);
    }

    private async Task<IVirtualDirectory> MakeDirInternalAsync(
        string childName,
        FileAttributes attributes,
        CancellationToken cancellationToken
    )
    {
        string parentId = await FileSystem.GetFileIdAsync(RelativePath, cancellationToken).ConfigureAwait(false);

        File driveFile = new()
        {
            Name = childName,
            MimeType = GoogleDriveFS.FolderMimeType,
            Parents = [parentId],
        };
        if (attributes.LastModifiedTime is DateTimeOffset lastModifiedTime)
        {
            driveFile.ModifiedTimeDateTimeOffset = lastModifiedTime;
        }

        FilesResource.CreateRequest request = FileSystem.DriveService.Files.Create(driveFile);
        request.Fields = "id";
        File created = await request.ExecuteAsync(cancellationToken).ConfigureAwait(false);

        string childPath = JoinRelativePath(childName);
        FileSystem.PutIdInCache(childPath, created.Id);
        return NewDir(childPath);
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
        string folderId = await FileSystem.GetFileIdAsync(RelativePath, cancellationToken);
        string? pageToken = null;
        do
        {
            FilesResource.ListRequest request = FileSystem.DriveService.Files.List();
            request.Q = $"'{GoogleDriveFS.EscapeDriveQueryStringLiteral(folderId)}' in parents and trashed=false";
            request.Fields = "nextPageToken,files(id,name,mimeType,size,modifiedTime)";
            request.PageToken = pageToken;
            request.PageSize = 500;
            request.Spaces = FileSystem.Spaces;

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
    public IVirtualDirectory GetDescendantDirectory(ReadOnlySpan<char> relativePath)
    {
        if (relativePath.IsEmpty)
        {
            return this;
        }
        return NewDir(GoogleDrivePathJoin(relativePath.ToString()));
    }

    /// <inheritdoc/>
    public IVirtualFile GetDescendantFile(ReadOnlySpan<char> relativePath)
    {
        return NewFile(GoogleDrivePathJoin(relativePath.ToString()));
    }

    private GoogleDriveFile NewFile(string path)
    {
        return new GoogleDriveFile(FileSystem, path);
    }

    private GoogleDriveDirectory NewDir(string path)
    {
        return new GoogleDriveDirectory(FileSystem, path);
    }

    private string GoogleDrivePathJoin(string pureRelativePath)
    {
        SanitizeRelativePath(pureRelativePath);
        return JoinRelativePath(pureRelativePath);
    }

    private string JoinRelativePath(string pureRelativePath)
    {
        return RelativePath.Length == 0
            ? pureRelativePath
            : $"{RelativePath}{PathParser.DIRECTORY_SEPARATOR_CHAR}{pureRelativePath}";
    }

    /// <exception cref="ArgumentException">The relative path was invalid.</exception>
    private static void SanitizeRelativePath(string pureRelativePath)
    {
        foreach (
            ReadOnlyMemory<char> part in PathParser.IterateOverParts(pureRelativePath, allowTrailingSeparator: false)
        )
        {
            if (part.Length == 0)
            {
                throw new ArgumentException("Path must be relative, not absolute!", nameof(pureRelativePath));
            }
            SanitizeName(part.Span);
        }
    }
}
