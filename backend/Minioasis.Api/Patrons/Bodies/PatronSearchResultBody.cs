using Minioasis.Application.Patrons.Responses;

namespace Minioasis.Api.Patrons.Bodies;

/// <summary>
/// The JSON body of <c>searchPatrons</c>'s 200, the schema <c>PatronSearchResult</c> of
/// <c>contracts/minioasis.openapi.json</c>.
/// </summary>
internal sealed record PatronSearchResultBody(int Total, IReadOnlyList<PatronSummaryBody> Patrons)
{
    public static PatronSearchResultBody From(PatronSearchResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return new PatronSearchResultBody(response.Total, [.. response.Patrons.Select(PatronSummaryBody.From)]);
    }
}
