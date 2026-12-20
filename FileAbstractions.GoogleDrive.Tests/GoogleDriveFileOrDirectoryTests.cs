using FileAbstractions.GoogleDrive.Tests.Fakes;
using Xunit;

namespace FileAbstractions.GoogleDrive.Tests;

public class GoogleDriveFileOrDirectoryTests
{
    [Fact]
    public async Task GetFileSystemAttributesUsesStorageQuota()
    {
        FakeGoogleDriveServer server = new()
        {
            StorageQuota = new FakeStorageQuota(
                Limit: 1000,
                Usage: 400,
                UsageInDrive: 250,
                UsageInDriveTrash: 50
            ),
        };
        using GoogleDriveFS fs = new(server.CreateService());
        GoogleDriveDirectory directory = new(fs, relativePath: "");

        FileSystemAttributes attributes = await directory.GetFileSystemAttributesAsync(
            TestContext.Current.CancellationToken
        );

        Assert.Equal(1000, attributes.TotalSize);
        Assert.Equal(750, attributes.TotalFreeSpace);
        Assert.Equal(600, attributes.AvailableFreeSpace);
    }

    [Fact]
    public async Task GetFileSystemAttributesUsesMaxValueLimitWhenQuotaIsUnlimited()
    {
        FakeGoogleDriveServer server = new()
        {
            StorageQuota = new FakeStorageQuota(Limit: null, Usage: 400, UsageInDrive: 250),
        };
        using GoogleDriveFS fs = new(server.CreateService());
        GoogleDriveDirectory directory = new(fs, relativePath: "");

        FileSystemAttributes attributes = await directory.GetFileSystemAttributesAsync(
            TestContext.Current.CancellationToken
        );

        Assert.Equal(long.MaxValue, attributes.TotalSize);
        Assert.Equal(long.MaxValue - 250, attributes.TotalFreeSpace);
        Assert.Equal(long.MaxValue - 400, attributes.AvailableFreeSpace);
    }

    [Fact]
    public async Task GetFileSystemAttributesReturnsZerosWhenQuotaIsMissing()
    {
        FakeGoogleDriveServer server = new();
        using GoogleDriveFS fs = new(server.CreateService());
        GoogleDriveDirectory directory = new(fs, relativePath: "");

        FileSystemAttributes attributes = await directory.GetFileSystemAttributesAsync(
            TestContext.Current.CancellationToken
        );

        Assert.Equal(0, attributes.TotalSize);
        Assert.Equal(0, attributes.TotalFreeSpace);
        Assert.Equal(0, attributes.AvailableFreeSpace);
    }

    [Fact]
    public async Task GetFileSystemAttributesHonorsCancellation()
    {
        FakeGoogleDriveServer server = new() { StorageQuota = new FakeStorageQuota(Limit: 1000) };
        using GoogleDriveFS fs = new(server.CreateService());
        GoogleDriveDirectory directory = new(fs, relativePath: "");
        using CancellationTokenSource cts = new();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            directory.GetFileSystemAttributesAsync(cts.Token)
        );
    }
}
