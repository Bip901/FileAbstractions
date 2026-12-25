namespace FileAbstractions;

/// <summary>
/// Signifies that changes are applied to the underlying object only when disposing the stream.
/// </summary>
public interface ICommitOnDispose
{
    /// <summary>
    /// Whether to commit the changes when this is disposed. Defaults to true.
    /// </summary>
    bool CommitOnDispose { get; set; }
}
