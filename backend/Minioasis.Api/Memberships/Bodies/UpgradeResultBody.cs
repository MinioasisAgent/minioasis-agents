using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Memberships.Responses;

namespace Minioasis.Api.Memberships.Bodies;

/// <summary>
/// The JSON body of <c>upgradeMembership</c>'s 200, the schema <c>UpgradeResult</c> of
/// <c>contracts/minioasis.openapi.json</c>.
/// </summary>
internal sealed record UpgradeResultBody(
    string PatronTypeId,
    DateOnly ExpiryDate,
    decimal Amount,
    string Payment,
    string? StoppedAt)
{
    public static UpgradeResultBody From(UpgradeResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return new UpgradeResultBody(
            response.PatronTypeId,
            response.ExpiryDate,
            response.Amount,
            MembershipBodyValues.Payment(response.Payment),
            response.StoppedAt switch
            {
                null => null,
                UpgradeStep.PatronType => "patron_type",
                UpgradeStep.Payment => "payment",
                _ => throw new ArgumentOutOfRangeException(nameof(response), response.StoppedAt, "No such step."),
            });
    }
}
