using Minioasis.Application.Patrons.Responses;

namespace Minioasis.Api.Patrons.Bodies;

/// <summary>
/// One entry of <c>listPatronGroups</c>, the schema <c>PatronGroup</c> of <c>contracts/minioasis.openapi.json</c>.
/// </summary>
internal sealed record PatronGroupBody(string Id, string Name)
{
    public static PatronGroupBody From(PatronGroupResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return new PatronGroupBody(response.Id, response.Name);
    }
}
