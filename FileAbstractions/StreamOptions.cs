using System.IO;

namespace FileAbstractions;

/// <summary>
/// Options for opening a stream (e.g. <see cref="IReadable"/> or <see cref="IWritable"/>).
/// These are merely a hint; The stream opener may interpret them as desired.
/// </summary>
public sealed class StreamOptions
{
    /// <summary>
    /// Whether the caller plans to call <see cref="Stream.Seek"/> on the returned stream.
    /// </summary>
    public bool SeekingDesired { get; set; }

    /// <summary>
    /// Desired <see cref="FileShare"/> mode, or null if the caller doesn't care.
    /// The callee should not throw an exception if an unsupported file share mode is requested,
    /// but rather silently ignore it.
    /// </summary>
    public FileShare? FileShare { get; set; }

    /// <summary>
    /// How far ahead, in bytes, does the caller intend to read into the stream (past the Position at the initial read) over its lifetime.
    /// Defaults to -1, i.e. the caller doesn't care/know.
    /// </summary>
    /// <remarks>This only affects reads. Negative values should be treated as -1.</remarks>
    public long IntendedReadLength { get; set; } = -1;
}
