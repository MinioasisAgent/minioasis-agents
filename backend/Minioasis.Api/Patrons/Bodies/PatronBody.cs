using Minioasis.Application.Patrons.Responses;
using PaymentState = Minioasis.Application.Patrons.Models.EnrolmentFeePayment;

namespace Minioasis.Api.Patrons.Bodies;

/// <summary>
/// The JSON body of <c>addPatron</c>'s 201, the schema <c>Patron</c> of <c>contracts/minioasis.openapi.json</c>.
/// </summary>
internal sealed record PatronBody(
    string Id,
    string CardNumber,
    string FirstName,
    string LastName,
    decimal EnrolmentFee,
    string EnrolmentFeePayment,
    decimal Deposit,
    string? StoppedAt)
{
    public static PatronBody From(AddPatronResponse response)
    {
        return new PatronBody(
            response.Id,
            response.CardNumber,
            response.FirstName,
            response.LastName,
            response.EnrolmentFee,
            response.EnrolmentFeePayment switch
            {
                PaymentState.None => "none",
                PaymentState.Recorded => "recorded",
                PaymentState.NotConfirmed => "not_confirmed",
                _ => throw new ArgumentOutOfRangeException(nameof(response), response.EnrolmentFeePayment, "No such state of payment."),
            },
            response.Deposit,
            MoneyStepValue.Of(response.StoppedAt));
    }
}
