using Minioasis.Application.Members.Responses;

namespace Minioasis.Api.Members.Bodies;

/// <summary>
/// One entry of <c>listMemberGroups</c>, the schema <c>MemberGroup</c> of <c>contracts/minioasis.openapi.json</c>.
/// </summary>
internal sealed record MemberGroupBody(string Id, string Name)
{
    public static MemberGroupBody From(MemberGroupResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return new MemberGroupBody(response.Id, response.Name);
    }
}
