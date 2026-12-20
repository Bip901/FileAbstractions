using System.Net;
using System.Text.Json;

namespace FileAbstractions.GoogleDrive.Tests.Fakes;

internal sealed partial class FakeGoogleDriveServer
{
    private HttpResponseMessage HandleAbout()
    {
        FakeStorageQuota? quota = StorageQuota;
        string response = quota is null
            ? """{}"""
            : JsonSerializer.Serialize(
                new
                {
                    storageQuota = new
                    {
                        limit = quota.Limit,
                        usage = quota.Usage,
                        usageInDrive = quota.UsageInDrive,
                        usageInDriveTrash = quota.UsageInDriveTrash,
                    },
                }
            );
        return Json(HttpStatusCode.OK, response);
    }
}
