using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Memberships.UseCases;

/// <summary>
/// What every membership operation reads before it decides: the patron types, in the order of the patron type list,
/// the patron's membership, and the patron's current type.
/// </summary>
internal sealed record MembershipContext(
    IReadOnlyList<PatronCategory> PatronTypes,
    StoredMembership Membership,
    PatronCategory CurrentType)
{
    /// <summary>The patron type with this code, or <c>null</c>.</summary>
    public PatronCategory? TypeOf(string code) =>
        PatronTypes.FirstOrDefault(type => string.Equals(type.Code, code, StringComparison.Ordinal));
}
