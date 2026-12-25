using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace FileAbstractions;

/// <summary>
/// A file that can be written to.
/// </summary>
public interface IWritable
{
    /// <summary>
    /// Opens this file for writing.
    /// </summary>
    /// <exception cref="OperationCanceledException">The operation was canceled.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The given file mode is not supported.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="IOException">The file already exists and <paramref name="fileMode"/> was <see cref="FileMode.CreateNew"/>, or another IO exception occurred.</exception>
    Task<Stream> OpenWriteAsync(FileMode fileMode, StreamOptions options, CancellationToken cancellationToken);

    /// <summary>
    /// Indicates whether the stream returned from <see cref="OpenWriteAsync"/> would implement <see cref="ICommitOnDispose"/>.
    /// </summary>
    bool WriteStreamIsCommitOnDispose { get; }
}
