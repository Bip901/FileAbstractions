using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Google.Apis.Drive.v3;
using Google.Apis.Http;
using Google.Apis.Services;

namespace FileAbstractions.GoogleDrive.Tests;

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

/// <summary>
/// An in-memory fake Google Drive server backed by a <see cref="DriveService"/> HTTP handler.
/// </summary>
internal sealed class FakeGoogleDriveServer
{
    private static readonly Regex NameQueryPattern = new(
        @"^'((?:\\.|[^'\\])*)' in parents and name\s*=\s*'((?:\\.|[^'\\])*)' and trashed\s*=\s*false$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant
    );

    private static readonly Regex ChildrenQueryPattern = new(
        @"^'((?:\\.|[^'\\])*)' in parents and trashed\s*=\s*false$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant
    );

    private readonly List<FakeDriveFile> files = [];

    public FakeGoogleDriveServer(params FakeDriveFile[] files)
    {
        this.files.AddRange(files);
    }

    public int RequestCount => RequestUris.Count;

    public List<Uri> RequestUris { get; } = [];

    public int? MaxPageSize { get; init; }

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
        RequestUris.Add(request.RequestUri!);

        if (request.Method == HttpMethod.Post && request.RequestUri!.AbsolutePath == "/drive/v3/files")
        {
            return await HandleCreateAsync(request, cancellationToken).ConfigureAwait(false);
        }

        if (request.Method != HttpMethod.Get || request.RequestUri!.AbsolutePath != "/drive/v3/files")
        {
            return Json(HttpStatusCode.NotFound, """{"error":{"message":"Unsupported request"}}""");
        }

        Dictionary<string, string> query = ParseQuery(request.RequestUri.Query);
        if (!query.TryGetValue("q", out string? q))
        {
            return Json(HttpStatusCode.BadRequest, """{"error":{"message":"Missing q"}}""");
        }

        IEnumerable<FakeDriveFile> matches;
        Match nameMatch = NameQueryPattern.Match(q);
        if (nameMatch.Success)
        {
            string parentId = UnescapeQueryLiteral(nameMatch.Groups[1].Value);
            string name = UnescapeQueryLiteral(nameMatch.Groups[2].Value);
            matches = files.Where(file =>
                !file.Trashed
                && string.Equals(file.ParentId, parentId, StringComparison.Ordinal)
                && string.Equals(file.Name, name, StringComparison.Ordinal)
            );
        }
        else
        {
            Match childrenMatch = ChildrenQueryPattern.Match(q);
            if (!childrenMatch.Success)
            {
                return Json(HttpStatusCode.BadRequest, """{"error":{"message":"Unsupported query"}}""");
            }

            string parentId = UnescapeQueryLiteral(childrenMatch.Groups[1].Value);
            matches = files.Where(file =>
                !file.Trashed && string.Equals(file.ParentId, parentId, StringComparison.Ordinal)
            );
        }

        if (
            query.TryGetValue("orderBy", out string? orderBy)
            && string.Equals(orderBy, "createdTime", StringComparison.Ordinal)
        )
        {
            matches = matches
                .OrderBy(file => file.CreatedTime ?? DateTimeOffset.MaxValue)
                .ThenBy(file => file.Id, StringComparer.Ordinal);
        }
        else
        {
            matches = matches
                .OrderBy(file => file.Name, StringComparer.Ordinal)
                .ThenBy(file => file.Id, StringComparer.Ordinal);
        }

        List<FakeDriveFile> ordered = matches.ToList();
        int start = 0;
        if (
            query.TryGetValue("pageToken", out string? pageToken)
            && int.TryParse(pageToken, CultureInfo.InvariantCulture, out int parsedToken)
        )
        {
            start = parsedToken;
        }

        int pageSize = ordered.Count - start;
        int requestedPageSize = pageSize;
        if (
            query.TryGetValue("pageSize", out string? pageSizeText)
            && int.TryParse(pageSizeText, CultureInfo.InvariantCulture, out int parsedPageSize)
        )
        {
            requestedPageSize = parsedPageSize;
        }
        if (MaxPageSize.HasValue)
        {
            requestedPageSize = Math.Min(requestedPageSize, MaxPageSize.Value);
        }
        pageSize = Math.Min(pageSize, requestedPageSize);

        List<FakeDriveFile> page = start < ordered.Count ? ordered.GetRange(start, Math.Max(0, pageSize)) : [];
        int nextIndex = start + page.Count;
        string? nextPageToken = nextIndex < ordered.Count ? nextIndex.ToString(CultureInfo.InvariantCulture) : null;

        string response = JsonSerializer.Serialize(
            new
            {
                nextPageToken,
                files = page.Select(file => new
                    {
                        id = file.Id,
                        name = file.Name,
                        mimeType = file.MimeType,
                        size = file.Size?.ToString(CultureInfo.InvariantCulture),
                        modifiedTime = file
                            .ModifiedTime?.ToUniversalTime()
                            .ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture),
                    })
                    .ToArray(),
            }
        );
        return Json(HttpStatusCode.OK, response);
    }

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

    private static Dictionary<string, string> ParseQuery(string query)
    {
        Dictionary<string, string> values = new(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(query))
        {
            return values;
        }

        string trimmed = query.StartsWith('?') ? query[1..] : query;
        foreach (string pair in trimmed.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int equals = pair.IndexOf('=');
            if (equals < 0)
            {
                values[WebUtility.UrlDecode(pair)] = string.Empty;
                continue;
            }
            string key = WebUtility.UrlDecode(pair[..equals]);
            string value = WebUtility.UrlDecode(pair[(equals + 1)..]);
            values[key] = value;
        }
        return values;
    }

    private static string UnescapeQueryLiteral(string value)
    {
        StringBuilder builder = new(value.Length);
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (c == '\\' && i + 1 < value.Length)
            {
                i++;
                builder.Append(value[i]);
                continue;
            }
            builder.Append(c);
        }
        return builder.ToString();
    }

    private static HttpResponseMessage Json(HttpStatusCode statusCode, string json)
    {
        return new HttpResponseMessage(statusCode)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
    }

    private sealed class RecordingHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond;

        public RecordingHttpMessageHandler(
            Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond
        )
        {
            this.respond = respond;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            return respond(request, cancellationToken);
        }
    }
}
