using System.Globalization;
using System.Net;
using System.Text.Json;

namespace FileAbstractions.GoogleDrive.Tests.Fakes;

internal sealed partial class FakeGoogleDriveServer
{
    private async Task<HttpResponseMessage> HandleCreateAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        string body = await request.Content!.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        using JsonDocument document = JsonDocument.Parse(body);
        JsonElement bodyObject = document.RootElement;

        string name = bodyObject.GetProperty("name").GetString()!;
        string mimeType = bodyObject.GetProperty("mimeType").GetString()!;
        string parentId = bodyObject.GetProperty("parents")[0].GetString()!;
        DateTimeOffset? modifiedTime = null;
        if (
            bodyObject.TryGetProperty("modifiedTime", out JsonElement modifiedTimeElement)
            && modifiedTimeElement.ValueKind == JsonValueKind.String
            && DateTimeOffset.TryParse(
                modifiedTimeElement.GetString(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out DateTimeOffset parsedModifiedTime
            )
        )
        {
            modifiedTime = parsedModifiedTime;
        }

        string id = $"created-{files.Count + 1}";
        files.Add(
            new FakeDriveFile(Id: id, ParentId: parentId, Name: name, MimeType: mimeType, ModifiedTime: modifiedTime)
        );

        string response = JsonSerializer.Serialize(
            new
            {
                id,
                name,
                mimeType,
                parents = new[] { parentId },
            }
        );
        return Json(HttpStatusCode.OK, response);
    }
}
