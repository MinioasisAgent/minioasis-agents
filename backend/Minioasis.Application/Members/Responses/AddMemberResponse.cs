using Minioasis.Application.Members.Models;

namespace Minioasis.Application.Members.Responses;

/// <summary>
/// The member that was added: the Koha number as a decimal string, the card number and the names as Koha stored
/// them, the enrolment fee of the member type, and the state of its payment.
/// </summary>
public sealed record AddMemberResponse(
    string Id,
    string CardNumber,
    string FirstName,
    string LastName,
    decimal EnrolmentFee,
    EnrolmentFeePayment EnrolmentFeePayment);
