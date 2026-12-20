using Xunit;

namespace FileAbstractions.GoogleDrive.Tests;

public class GoogleDriveDirectoryTests
{
    [Fact]
    public async Task ListChildrenReturnsEntriesFromRootDirectory()
    {
        DateTimeOffset modified = new(2024, 3, 4, 5, 6, 7, TimeSpan.Zero);
        FakeGoogleDriveServer server = new(
            new FakeDriveFile(Id: "folder-1", ParentId: "root", Name: "docs", MimeType: GoogleDriveFS.FolderMimeType),
            new FakeDriveFile(
                Id: "file-1",
                ParentId: "root",
                Name: "notes.txt",
                MimeType: "text/plain",
                Size: 123,
                ModifiedTime: modified
            ),
            new FakeDriveFile(Id: "other", ParentId: "somewhere-else", Name: "ignored.txt")
        );
        using GoogleDriveFS fs = new(server.CreateService());
        GoogleDriveDirectory directory = new(fs, relativePath: "");

        List<FileEntry> children = await ToListAsync(directory.ListChildren(TestContext.Current.CancellationToken));

        Assert.Equal(2, children.Count);
        Assert.Contains(
            children,
            child => child.Name == "docs" && child.IsDirectory && child.Attributes.FileSize == null
        );
        FileEntry file = Assert.Single(children, child => child.Name == "notes.txt");
        Assert.False(file.IsDirectory);
        Assert.Equal(123UL, file.Attributes.FileSize);
        Assert.Equal(modified, file.Attributes.LastModifiedTime);
    }

    [Fact]
    public async Task ListChildrenResolvesNestedDirectoryPath()
    {
        FakeGoogleDriveServer server = new(
            new FakeDriveFile(Id: "dir-id", ParentId: "root", Name: "dir", MimeType: GoogleDriveFS.FolderMimeType),
            new FakeDriveFile(Id: "child-id", ParentId: "dir-id", Name: "child.txt", MimeType: "text/plain", Size: 1)
        );
        using GoogleDriveFS fs = new(server.CreateService());
        GoogleDriveDirectory directory = new(fs, relativePath: "dir");

        List<FileEntry> children = await ToListAsync(directory.ListChildren(TestContext.Current.CancellationToken));

        FileEntry child = Assert.Single(children);
        Assert.Equal("child.txt", child.Name);
        Assert.False(child.IsDirectory);
    }

    [Fact]
    public async Task ListChildrenReturnsAllPages()
    {
        FakeGoogleDriveServer server = new(
            new FakeDriveFile(Id: "file-a", ParentId: "root", Name: "a.txt"),
            new FakeDriveFile(Id: "file-b", ParentId: "root", Name: "b.txt"),
            new FakeDriveFile(Id: "file-c", ParentId: "root", Name: "c.txt")
        )
        {
            MaxPageSize = 2,
        };
        using GoogleDriveFS fs = new(server.CreateService());
        GoogleDriveDirectory directory = new(fs, relativePath: "");

        List<FileEntry> children = await ToListAsync(directory.ListChildren(TestContext.Current.CancellationToken));

        Assert.Equal(new[] { "a.txt", "b.txt", "c.txt" }, children.Select(child => child.Name).ToArray());
        Assert.True(server.RequestCount >= 2);
    }

    private static async Task<List<T>> ToListAsync<T>(IAsyncEnumerable<T> source)
    {
        List<T> items = [];
        await foreach (T item in source)
        {
            items.Add(item);
        }
        return items;
    }
}
