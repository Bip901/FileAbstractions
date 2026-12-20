using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace FileAbstractions;

/// <summary>
/// A directory, which is a special file that aggregates other files within it.
/// </summary>
public interface IVirtualDirectory : IVirtualFileOrDirectory
{
    /// <summary>
    /// Returns an <see cref="IVirtualFile"/> that represents this directory's child named <paramref name="name"/>.
    /// The file may or may not exist at the time this method is called.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="name"/> is not a valid file name in this filesystem, e.g. empty.</exception>
    IVirtualFile GetChildFile(ReadOnlySpan<char> name);

    /// <summary>
    /// Returns an <see cref="IVirtualDirectory"/> that represents this directory's child named <paramref name="name"/>.
    /// The directory may or may not exist at the time this method is called.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="name"/> is not a valid file name in this filesystem, e.g. empty.</exception>
    IVirtualDirectory GetChildDir(ReadOnlySpan<char> name);

    /// <summary>
    /// Returns the child file or directory with the given name.
    /// If you already know whether you expect a file or a directory, use <see cref="GetChildFile"/> or <see cref="GetChildDir"/> instead.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="name"/> is not a valid file name in this filesystem, e.g. empty.</exception>
    /// <exception cref="FileNotFoundException"/>
    /// <exception cref="NotSupportedException"/>
    /// <remarks>
    /// The returned instance is not guaranteed to be a <see cref="IVirtualFile"/> <b>nor</b> a <see cref="IVirtualDirectory"/>,
    /// since deciding the instance type requires querying the filesystem and this method is not async.
    /// Instead, the returned object implements <see cref="IVirtualFileOrDirectory"/> to allow operations that don't
    /// require distinguishing between files or directories.
    /// </remarks>
    IVirtualFileOrDirectory GetChild(ReadOnlySpan<char> name);

    /// <summary>
    /// Creates an empty directory.
    /// This behaves like mkdir, which means it will <b>not</b> create parents.
    /// On filesystems that require unique file names, fails with <see cref="IOException"/> if the target already exists.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="name"/> is not a valid file name in this filesystem, e.g. empty.</exception>
    /// <exception cref="DirectoryNotFoundException">Either this directory or one of its parents do not exist.</exception>
    /// <exception cref="IOException"/>
    /// <exception cref="OperationCanceledException"/>
    /// <returns>An object representing the created directory.</returns>
    Task<IVirtualDirectory> MakeDirAsync(
        ReadOnlySpan<char> name,
        FileAttributes attributes,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Enumerates the direct children of this directory.
    /// </summary>
    /// <exception cref="DirectoryNotFoundException">Either this directory or one of its parents do not exist.</exception>
    /// <exception cref="IOException"/>
    /// <exception cref="OperationCanceledException"/>
    IAsyncEnumerable<FileEntry> ListChildren(CancellationToken cancellationToken);

    /// <summary>
    /// Enumerates the direct children of this directory.
    /// When implemented by a concrete class, yields null between response chunks that are not immediately available, e.g. require an additional round-trip to complete.
    /// </summary>
    /// <exception cref="DirectoryNotFoundException">Either this directory or one of its parents do not exist.</exception>
    /// <exception cref="IOException"/>
    /// <exception cref="OperationCanceledException"/>
    IAsyncEnumerable<FileEntry?> ListChildren_WithPageIndicators(CancellationToken cancellationToken)
    {
        return ListChildren(cancellationToken);
    }

    /// <summary>
    /// Returns the descendant directory specified by the given relative path, for example a/b/c, where an empty string returns this.
    /// </summary>
    /// <remarks>
    /// The default implementation is slow.
    /// Implementers of this interface should override the default implementation if they can short-circuit it
    /// and return a result directly, to avoid recursive virtual calls and allocating an object for each intermediate directory.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="relativePath"/> is not a valid virtual path, or one of its components is not a valid name in this filesystem.</exception>
    IVirtualDirectory GetDescendantDirectory(ReadOnlySpan<char> relativePath)
    {
        if (relativePath.IsEmpty)
        {
            return this;
        }
        relativePath = PathParser.StripFirstComponent(relativePath, out ReadOnlySpan<char> firstComponent);
        if (firstComponent.IsEmpty)
        {
            throw new ArgumentException("Empty subdirectory names are not allowed.", nameof(relativePath));
        }
        return GetChildDir(firstComponent).GetDescendantDirectory(relativePath);
    }

    /// <summary>
    /// Returns the descendant file specified by the given relative path, for example a/b/c.
    /// </summary>
    /// <remarks>
    /// The default implementation is slow (although not as slow if <see cref="GetDescendantDirectory"/> is overridden).
    /// Implementers of this interface should override the default implementation if they can short-circuit it
    /// and return a result directly, to avoid recursive virtual calls and allocating an object for each intermediate directory.
    /// </remarks>
    /// <exception cref="ArgumentException"><paramref name="relativePath"/> is not a valid virtual path, or one of its components is not a valid name in this filesystem.</exception>
    IVirtualFile GetDescendantFile(ReadOnlySpan<char> relativePath)
    {
        if (relativePath.IsEmpty)
        {
            throw new ArgumentException("Path is empty", nameof(relativePath));
        }
        ReadOnlySpan<char> parentName = PathParser.GetParentDirectory(
            relativePath,
            out ReadOnlySpan<char> fileName,
            allowTrailingSeparator: false
        );
        return GetDescendantDirectory(parentName).GetChildFile(fileName);
    }
}
