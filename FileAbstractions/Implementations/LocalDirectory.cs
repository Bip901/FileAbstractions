using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace FileAbstractions.Implementations;

/// <summary>
/// An implementation of <see cref="IVirtualDirectory"/> backed by the operating system's filesystem.
/// </summary>
public class LocalDirectory(string localPath) : LocalFileOrDirectory(localPath), IVirtualDirectory
{
    /// <inheritdoc/>
    public override Task DeleteAsync(CancellationToken cancellationToken)
    {
        Directory.Delete(LocalPath);
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    protected override void MoveTo(string newLocalPath, bool allowOverwrite)
    {
        if (allowOverwrite)
        {
            try
            {
                Directory.Delete(newLocalPath);
            }
            catch (DirectoryNotFoundException)
            {
                // Good, no need to delete
            }
        }
        Directory.Move(LocalPath, newLocalPath);
    }

    /// <inheritdoc/>
    protected override FileSystemInfo GetFileSystemInfo()
    {
        if (!Directory.Exists(LocalPath))
        {
            throw new DirectoryNotFoundException($"Directory {LocalPath} does not exist");
        }
        return new DirectoryInfo(LocalPath);
    }

    /// <inheritdoc/>
    public IVirtualFileOrDirectory GetChild(ReadOnlySpan<char> name)
    {
        SanitizeName(name);
        string localPath = Path.Join(LocalPath, name);
        if (File.Exists(localPath))
        {
            return NewFile(localPath);
        }
        else if (Directory.Exists(localPath))
        {
            return NewDir(localPath);
        }
        throw new FileNotFoundException();
    }

    /// <inheritdoc/>
    public IVirtualFile GetChildFile(ReadOnlySpan<char> name)
    {
        SanitizeName(name);
        return NewFile(Path.Join(LocalPath, name));
    }

    /// <inheritdoc/>
    public IVirtualDirectory GetChildDir(ReadOnlySpan<char> name)
    {
        SanitizeName(name);
        return NewDir(Path.Join(LocalPath, name));
    }

    /// <inheritdoc/>
    public Task<IVirtualDirectory> MakeDirAsync(
        ReadOnlySpan<char> name,
        FileAttributes attributes,
        CancellationToken cancellationToken
    )
    {
        SanitizeName(name);
        string newDirPath = Path.Join(LocalPath, name);
        if (!Directory.Exists(LocalPath))
        {
            throw new DirectoryNotFoundException($"Directory not found: {LocalPath}");
        }
        if (Directory.Exists(newDirPath))
        {
            throw new IOException($"Directory already exists: {newDirPath}");
        }
        DirectoryInfo dirInfo = Directory.CreateDirectory(newDirPath);
        SetAttributes(dirInfo, attributes);
        return Task.FromResult((IVirtualDirectory)NewDir(newDirPath));
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<FileEntry> ListChildren([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        foreach (FileSystemInfo fileSystemInfo in new DirectoryInfo(LocalPath).EnumerateFileSystemInfos())
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return FileEntry.FromFileSystemInfo(fileSystemInfo);
        }
    }

    /// <inheritdoc/>
    public IVirtualDirectory GetDescendantDirectory(ReadOnlySpan<char> relativePath)
    {
        if (relativePath.IsEmpty)
        {
            return this;
        }
        return NewDir(LocalPathJoin(relativePath.ToString()));
    }

    /// <inheritdoc/>
    public IVirtualFile GetDescendantFile(ReadOnlySpan<char> relativePath)
    {
        return NewFile(LocalPathJoin(relativePath.ToString()));
    }

    private LocalFile NewFile(string path)
    {
        return new LocalFile(path) { FileShare = FileShare };
    }

    private LocalDirectory NewDir(string path)
    {
        return new LocalDirectory(path) { FileShare = FileShare };
    }

    private string LocalPathJoin(string pureRelativePath)
    {
        SanitizeRelativePath(pureRelativePath);
        // It just so happens that the pure path format matches that of practically all file systems.
        // (This was chosen deliberately, of course).
        // Therefore, use the sanitized relativePath directly as a local filesystem path.
        return Path.Join(LocalPath, pureRelativePath);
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
        // On Windows, relative paths can be rooted, e.g. "C:Folder". We don't want to allow them.
        if (Path.IsPathRooted(pureRelativePath))
        {
            throw new ArgumentException("Path must not be rooted!", nameof(pureRelativePath));
        }
    }
}
