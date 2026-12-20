using FileAbstractions.GoogleDrive.Tests.Fakes;
using Xunit;

namespace FileAbstractions.GoogleDrive.Tests;

public class GoogleDriveFSTests
{
    [Fact]
    public async Task EmptyPathReturnsConfiguredRootId()
    {
        FakeGoogleDriveServer server = new();
        using GoogleDriveFS fs = new(server.CreateService(), rootDirectoryId: "custom-root");

        string id = await fs.GetFileIdAsync("", TestContext.Current.CancellationToken);

        Assert.Equal("custom-root", id);
        Assert.Equal(0, server.RequestCount);
    }

    [Fact]
    public async Task ResolvesNestedPathAgainstDummyDriveStructure()
    {
        FakeGoogleDriveServer server = new(
            new FakeDriveFile(Id: "dir-id", ParentId: "root", Name: "dir"),
            new FakeDriveFile(Id: "file-id", ParentId: "dir-id", Name: "file.txt")
        );
        using GoogleDriveFS fs = new(server.CreateService());

        string dirId = await fs.GetFileIdAsync("dir", TestContext.Current.CancellationToken);
        string fileId = await fs.GetFileIdAsync("dir/file.txt", TestContext.Current.CancellationToken);

        Assert.Equal("dir-id", dirId);
        Assert.Equal("file-id", fileId);
    }

    [Fact]
    public async Task UsesCachedResultsInsteadOfQueryingDriveAgain()
    {
        FakeGoogleDriveServer server = new(
            new FakeDriveFile(Id: "dir-id", ParentId: "root", Name: "dir"),
            new FakeDriveFile(Id: "file-id", ParentId: "dir-id", Name: "file.txt")
        );
        using GoogleDriveFS fs = new(server.CreateService(), idCacheTTL: double.PositiveInfinity);

        string first = await fs.GetFileIdAsync("dir/file.txt", TestContext.Current.CancellationToken);
        int requestsAfterFirstResolution = server.RequestCount;
        string second = await fs.GetFileIdAsync("dir/file.txt", TestContext.Current.CancellationToken);

        Assert.Equal("file-id", first);
        Assert.Equal("file-id", second);
        Assert.Equal(requestsAfterFirstResolution, server.RequestCount);
    }

    [Fact]
    public async Task ResolvesAgainWhenCachedEntryHasExpired()
    {
        FakeGoogleDriveServer server = new(new FakeDriveFile(Id: "file-id", ParentId: "root", Name: "file.txt"));
        using GoogleDriveFS fs = new(server.CreateService(), idCacheTTL: 0);

        _ = await fs.GetFileIdAsync("file.txt", TestContext.Current.CancellationToken);
        int requestsAfterFirstResolution = server.RequestCount;
        _ = await fs.GetFileIdAsync("file.txt", TestContext.Current.CancellationToken);

        Assert.Equal("file-id", await fs.GetFileIdAsync("file.txt", TestContext.Current.CancellationToken));
        Assert.True(server.RequestCount > requestsAfterFirstResolution);
    }

    [Fact]
    public async Task MissingPathThrowsFileNotFoundException()
    {
        FakeGoogleDriveServer server = new(new FakeDriveFile(Id: "dir-id", ParentId: "root", Name: "dir"));
        using GoogleDriveFS fs = new(server.CreateService());

        FileNotFoundException exception = await Assert.ThrowsAsync<FileNotFoundException>(() =>
            fs.GetFileIdAsync("dir/missing.txt", TestContext.Current.CancellationToken)
        );

        Assert.Contains("dir/missing.txt", exception.Message);
    }

    [Fact]
    public async Task DuplicateNamesResolveToOldestCreatedFile()
    {
        FakeGoogleDriveServer server = new(
            new FakeDriveFile(
                Id: "newer",
                ParentId: "root",
                Name: "report.txt",
                CreatedTime: new DateTimeOffset(2024, 2, 1, 0, 0, 0, TimeSpan.Zero)
            ),
            new FakeDriveFile(
                Id: "oldest",
                ParentId: "root",
                Name: "report.txt",
                CreatedTime: new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero)
            )
        );
        using GoogleDriveFS fs = new(server.CreateService());

        string id = await fs.GetFileIdAsync("report.txt", TestContext.Current.CancellationToken);

        Assert.Equal("oldest", id);
    }

    [Fact]
    public async Task ResolvesNamesWithSpecialCharacters()
    {
        const string name = "it's \\ fine";
        FakeGoogleDriveServer server = new(new FakeDriveFile(Id: "special-id", ParentId: "root", Name: name));
        using GoogleDriveFS fs = new(server.CreateService());

        string id = await fs.GetFileIdAsync(name, TestContext.Current.CancellationToken);

        Assert.Equal("special-id", id);
    }

    [Theory]
    [InlineData("/absolute")]
    [InlineData("trailing/")]
    [InlineData("a//b")]
    public async Task InvalidPathsThrowArgumentException(string path)
    {
        FakeGoogleDriveServer server = new(new FakeDriveFile(Id: "file-id", ParentId: "root", Name: "a"));
        using GoogleDriveFS fs = new(server.CreateService());

        await Assert.ThrowsAsync<ArgumentException>(() =>
            fs.GetFileIdAsync(path, TestContext.Current.CancellationToken)
        );
        Assert.Equal(0, server.RequestCount);
    }

    [Fact]
    public async Task CanceledTokenThrowsBeforeQueryingDrive()
    {
        FakeGoogleDriveServer server = new(new FakeDriveFile(Id: "file-id", ParentId: "root", Name: "a"));
        using GoogleDriveFS fs = new(server.CreateService());
        using CancellationTokenSource cancellation = new();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fs.GetFileIdAsync("a", cancellation.Token));
        Assert.Equal(0, server.RequestCount);
    }
}
