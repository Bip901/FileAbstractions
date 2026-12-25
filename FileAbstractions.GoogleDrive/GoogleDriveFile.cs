using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace FileAbstractions.GoogleDrive;

/// <summary>
/// An implementation of <see cref="IVirtualFile"/> backed by Google Drive.
/// </summary>
public class GoogleDriveFile(GoogleDriveFS googleDriveFS, string relativePath)
    : GoogleDriveFileOrDirectory(googleDriveFS, relativePath),
        IReadableVirtualFile,
        IReadableWriteable
{
    /// <inheritdoc/>
    public bool WriteStreamIsCommitOnDispose => true;

    /// <inheritdoc/>
    public Task<Stream> OpenReadAsync(FileMode fileMode, StreamOptions options, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc/>
    public Task<Stream> OpenWriteAsync(FileMode fileMode, StreamOptions options, CancellationToken cancellationToken)
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc/>
    public Task<Stream> OpenReadWriteAsync(
        FileMode fileMode,
        StreamOptions options,
        CancellationToken cancellationToken
    )
    {
        throw new NotImplementedException();
    }

    /// <inheritdoc/>
    public Task<Stream> OpenAsync(
        FileMode fileMode,
        FileAccess fileAccess,
        StreamOptions options,
        CancellationToken cancellationToken
    )
    {
        throw new NotImplementedException();
    }
}
