using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Memberships.Responses;

namespace Minioasis.Api.Memberships.Bodies;

/// <summary>
/// The JSON body of <c>renewMembership</c>'s 200, the schema <c>RenewalResult</c> of
/// <c>contracts/minioasis.openapi.json</c>.
/// </summary>
internal sealed record RenewalResultBody(
    DateOnly ExpiryDate,
    string? NextPatronTypeId,
    DateOnly? NextPatronTypeFrom,
    decimal Fee,
    string Payment,
    string? StoppedAt)
{
    public static RenewalResultBody From(RenewalResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return new RenewalResultBody(
            response.ExpiryDate,
            response.NextPatronTypeId,
            response.NextPatronTypeFrom,
            response.Fee,
            MembershipBodyValues.Payment(response.Payment),
            response.StoppedAt switch
            {
                null => null,
                RenewalStep.NextType => "next_type",
                RenewalStep.Membership => "membership",
                RenewalStep.Termination => "termination",
                RenewalStep.Payment => "payment",
                _ => throw new ArgumentOutOfRangeException(nameof(response), response.StoppedAt, "No such step."),
            });
    }
}
