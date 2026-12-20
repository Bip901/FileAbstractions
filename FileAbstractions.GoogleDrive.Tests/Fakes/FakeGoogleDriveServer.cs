using System.Diagnostics;
using System.Net;
using System.Text;
using Google.Apis.Drive.v3;
using Google.Apis.Http;
using Google.Apis.Services;

namespace FileAbstractions.GoogleDrive.Tests.Fakes;

/// <summary>
/// An in-memory fake Google Drive server backed by a <see cref="DriveService"/> HTTP handler.
/// </summary>
internal sealed partial class FakeGoogleDriveServer
{
    private readonly List<FakeDriveFile> files = [];

    public FakeGoogleDriveServer(params FakeDriveFile[] files)
    {
        this.files.AddRange(files);
    }

    public int RequestCount => RequestUris.Count;

    public List<Uri> RequestUris { get; } = [];

    public int? MaxPageSize { get; init; }

    public FakeStorageQuota? StorageQuota { get; init; }

    public DriveService CreateService()
    {
        RecordingHttpMessageHandler handler = new(HandleAsync);
        HttpClientFromMessageHandlerFactory factory = new(
            _ => new HttpClientFromMessageHandlerFactory.ConfiguredHttpMessageHandler(handler, false, false)
        );
        return new DriveService(new BaseClientService.Initializer { HttpClientFactory = factory, GZipEnabled = false });
    }

    private async Task<HttpResponseMessage> HandleAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Debug.Assert(request.RequestUri is not null);
        RequestUris.Add(request.RequestUri);

        switch (request.RequestUri.AbsolutePath)
        {
            case "/drive/v3/files" when request.Method == HttpMethod.Post:
                return await HandleCreateAsync(request, cancellationToken).ConfigureAwait(false);
            case "/drive/v3/files" when request.Method == HttpMethod.Get:
                return HandleList(request);
            case "/drive/v3/about" when request.Method == HttpMethod.Get:
                return HandleAbout();
        }

        return Json(HttpStatusCode.NotFound, """{"error":{"message":"Unsupported request"}}""");
    }

    private static HttpResponseMessage Json(HttpStatusCode statusCode, string json)
    {
        return new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
    }
}
