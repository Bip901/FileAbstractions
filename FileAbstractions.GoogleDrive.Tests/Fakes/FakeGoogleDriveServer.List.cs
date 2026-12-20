using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace FileAbstractions.GoogleDrive.Tests.Fakes;

internal sealed partial class FakeGoogleDriveServer
{
    private static readonly Regex NameQueryPattern = new(
        @"^'((?:\\.|[^'\\])*)' in parents and name\s*=\s*'((?:\\.|[^'\\])*)' and trashed\s*=\s*false$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant
    );

    private static readonly Regex ChildrenQueryPattern = new(
        @"^'((?:\\.|[^'\\])*)' in parents and trashed\s*=\s*false$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant
    );

    private HttpResponseMessage HandleList(HttpRequestMessage request)
    {
        Dictionary<string, string> query = ParseQuery(request.RequestUri!.Query);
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

        if (query.TryGetValue("orderBy", out string? orderBy))
        {
            string[] orderByParts = orderBy.Split(
                ' ',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries
            );
            string orderByField = orderByParts.Length > 0 ? orderByParts[0] : string.Empty;
            string orderByDirection = orderByParts.Length > 1 ? orderByParts[1] : "asc";

            if (string.Equals(orderByField, "createdTime", StringComparison.Ordinal))
            {
                bool descending = string.Equals(orderByDirection, "desc", StringComparison.Ordinal);
                matches = descending
                    ? matches
                        .OrderByDescending(file => file.CreatedTime ?? DateTimeOffset.MinValue)
                        .ThenBy(file => file.Id, StringComparer.Ordinal)
                    : matches
                        .OrderBy(file => file.CreatedTime ?? DateTimeOffset.MaxValue)
                        .ThenBy(file => file.Id, StringComparer.Ordinal);
            }
            else
            {
                matches = matches
                    .OrderBy(file => file.Name, StringComparer.Ordinal)
                    .ThenBy(file => file.Id, StringComparer.Ordinal);
            }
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
}
