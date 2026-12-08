using Minioasis.Application.Members.Responses;

namespace Minioasis.Api.Members.Bodies;

/// <summary>
/// The JSON body of <c>searchMembers</c>'s 200, the schema <c>MemberSearchResult</c> of
/// <c>contracts/minioasis.openapi.json</c>.
/// </summary>
internal sealed record MemberSearchResultBody(int Total, IReadOnlyList<MemberSummaryBody> Members)
{
    public static MemberSearchResultBody From(MemberSearchResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return new MemberSearchResultBody(response.Total, [.. response.Members.Select(MemberSummaryBody.From)]);
    }
}
