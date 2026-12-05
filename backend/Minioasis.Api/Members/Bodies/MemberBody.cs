using Minioasis.Application.Members.Responses;
using PaymentState = Minioasis.Application.Members.Models.EnrolmentFeePayment;

namespace Minioasis.Api.Members.Bodies;

/// <summary>
/// The JSON body of <c>addMember</c>'s 201, the schema <c>Member</c> of <c>contracts/minioasis.openapi.json</c>.
/// </summary>
internal sealed record MemberBody(
    string Id,
    string CardNumber,
    string FirstName,
    string LastName,
    decimal EnrolmentFee,
    string EnrolmentFeePayment)
{
    public static MemberBody From(AddMemberResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return new MemberBody(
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
            });
    }
}
