using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Patrons.Responses;

/// <summary>
/// The patron that was added: the Koha number as a decimal string, the card number and the names as Koha stored them,
/// the enrolment fee of the patron type, the state of the one payment of the fee and the deposit, the deposit of the
/// patron type, and the step at which the recording of the money stopped, or <c>null</c> when it finished (brief 060,
/// rule 2, and part 5).
/// </summary>
public sealed record AddPatronResponse(
    string Id,
    string CardNumber,
    string FirstName,
    string LastName,
    decimal EnrolmentFee,
    EnrolmentFeePayment EnrolmentFeePayment,
    decimal Deposit,
    MoneyStep? StoppedAt);
