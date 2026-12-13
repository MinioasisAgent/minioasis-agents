using Minioasis.Api.Shared.Requests;
using Minioasis.Application.Titles.Requests;

namespace Minioasis.Api.Titles.Requests;

/// <summary>
/// Converts the body of <c>searchTitles</c> into the request of the use case (brief 010, part 3; brief 025, part 3; brief 032, part 3), as
/// <see cref="JsonSearchRequestBody"/> reads it.
/// </summary>
internal static class JsonSearchTitlesRequestMapper
{
    /// <summary>The fields of <c>TitleAdvancedSearch</c> in the contract.</summary>
    private static readonly IReadOnlySet<string> AdvancedNames = new HashSet<string>(StringComparer.Ordinal)
    {
        "title", "author", "isbn", "publisher", "series", "tag", "materialTypeId", "dateAddedFrom", "dateAddedTo", "copyBarcode",
        "copyShelfMark", "copySource", "copyStatus",
    };

    /// <summary>Reads the body; a body that <see cref="JsonSearchRequestBody"/> refuses gives <see cref="SearchTitlesRequest.Malformed"/>.</summary>
    public static async Task<SearchTitlesRequest> ReadAsync(HttpRequest request, CancellationToken cancellationToken) =>
        await JsonSearchRequestBody.ReadAsync(request, AdvancedNames, cancellationToken) is { } body
            ? new SearchTitlesRequest(body.Text, body.Page, body.PageSize, body.Advanced is { } fields ? Advanced(fields) : null)
            : SearchTitlesRequest.Malformed;

    private static TitleAdvancedSearchRequest Advanced(IReadOnlyDictionary<string, string?> fields) =>
        new()
        {
            Title = fields.GetValueOrDefault("title"),
            Author = fields.GetValueOrDefault("author"),
            Isbn = fields.GetValueOrDefault("isbn"),
            Publisher = fields.GetValueOrDefault("publisher"),
            Series = fields.GetValueOrDefault("series"),
            Tag = fields.GetValueOrDefault("tag"),
            MaterialTypeId = fields.GetValueOrDefault("materialTypeId"),
            DateAddedFrom = fields.GetValueOrDefault("dateAddedFrom"),
            DateAddedTo = fields.GetValueOrDefault("dateAddedTo"),
            CopyBarcode = fields.GetValueOrDefault("copyBarcode"),
            CopyShelfMark = fields.GetValueOrDefault("copyShelfMark"),
            CopySource = fields.GetValueOrDefault("copySource"),
            CopyStatus = fields.GetValueOrDefault("copyStatus"),
        };
}
