using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Memberships.Responses;

namespace Minioasis.Api.Memberships.Bodies;

/// <summary>
/// The JSON body of <c>listUpgradeOptions</c>'s 200, the schema <c>UpgradeOptions</c> of
/// <c>contracts/minioasis.openapi.json</c>. Each option is the schema <c>UpgradeOption</c>, whose names and values are
/// those of <see cref="UpgradeOptionResponse"/>; each date is written as <c>YYYY-MM-DD</c>.
/// </summary>
internal sealed record UpgradeOptionsBody(
    string? UnavailableBecause,
    string? BookedPatronTypeId,
    DateOnly? BookedFrom,
    IReadOnlyList<UpgradeOptionResponse> Options)
{
    public static UpgradeOptionsBody From(UpgradeOptionsResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return new UpgradeOptionsBody(
            response.UnavailableBecause switch
            {
                null => null,
                UpgradeUnavailableReason.Expired => "expired",
                UpgradeUnavailableReason.TypeBooked => "type_booked",
                UpgradeUnavailableReason.Terminated => "terminated",
                _ => throw new ArgumentOutOfRangeException(nameof(response), response.UnavailableBecause, "No such reason."),
            },
            response.BookedPatronTypeId,
            response.BookedFrom,
            response.Options);
    }
}
