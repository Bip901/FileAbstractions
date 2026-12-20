namespace FileAbstractions.GoogleDrive.Tests.Fakes;

internal sealed record FakeStorageQuota(
    long? Limit,
    long? Usage = null,
    long? UsageInDrive = null,
    long? UsageInDriveTrash = null
);
