using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Responses;

namespace Minioasis.Api.Patrons.Bodies;

/// <summary>
/// The JSON body of <c>terminatePatron</c>'s 200, the schema <c>TerminationResult</c> of
/// <c>contracts/minioasis.openapi.json</c>.
/// </summary>
internal sealed record TerminationResultBody(string Payment, string? StoppedAt)
{
    public static TerminationResultBody From(TerminationResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return new TerminationResultBody(
            response.Payment switch
            {
                TerminationPayment.None => "none",
                TerminationPayment.Recorded => "recorded",
                TerminationPayment.NotConfirmed => "not_confirmed",
                _ => throw new ArgumentOutOfRangeException(nameof(response), response.Payment, "No such state of payment."),
            },
            response.PaymentFailed ? "payment" : null);
    }
}
