namespace FileAbstractions.GoogleDrive.Tests.Fakes;

internal sealed record FakeDriveFile(
    string Id,
    string ParentId,
    string Name,
    string MimeType = "application/octet-stream",
    long? Size = null,
    DateTimeOffset? CreatedTime = null,
    DateTimeOffset? ModifiedTime = null,
    bool Trashed = false
);
