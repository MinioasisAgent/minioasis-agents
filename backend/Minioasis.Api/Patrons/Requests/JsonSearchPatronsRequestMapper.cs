using Minioasis.Api.Shared.Requests;
using Minioasis.Application.Patrons.Requests;

namespace Minioasis.Api.Patrons.Requests;

/// <summary>
/// Converts the body of <c>searchPatrons</c> into the request of the use case (brief 006, part 3; brief 016, part 3),
/// as <see cref="JsonSearchRequestBody"/> reads it.
/// </summary>
internal static class JsonSearchPatronsRequestMapper
{
    /// <summary>Reads the body; a body that <see cref="JsonSearchRequestBody"/> refuses gives <see cref="SearchPatronsRequest.Malformed"/>.</summary>
    public static async Task<SearchPatronsRequest> ReadAsync(HttpRequest request, CancellationToken cancellationToken) =>
        await JsonSearchRequestBody.ReadAsync(request, cancellationToken) is { } body
            ? new SearchPatronsRequest(body.Text, body.Page, body.PageSize)
            : SearchPatronsRequest.Malformed;
}
