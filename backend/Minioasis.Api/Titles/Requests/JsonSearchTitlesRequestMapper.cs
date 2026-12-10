using Minioasis.Api.Shared.Requests;
using Minioasis.Application.Titles.Requests;

namespace Minioasis.Api.Titles.Requests;

/// <summary>
/// Converts the body of <c>searchTitles</c> into the request of the use case (brief 010, part 3), as
/// <see cref="JsonSearchRequestBody"/> reads it.
/// </summary>
internal static class JsonSearchTitlesRequestMapper
{
    /// <summary>Reads the body; a body that <see cref="JsonSearchRequestBody"/> refuses gives <see cref="SearchTitlesRequest.Malformed"/>.</summary>
    public static async Task<SearchTitlesRequest> ReadAsync(HttpRequest request, CancellationToken cancellationToken) =>
        await JsonSearchRequestBody.ReadAsync(request, cancellationToken) is { } body
            ? new SearchTitlesRequest(body.Text, body.Page, body.PageSize)
            : SearchTitlesRequest.Malformed;
}
