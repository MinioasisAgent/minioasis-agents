using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Patrons.Responses;

/// <summary>
/// The patron that was added: the Koha number as a decimal string, the card number and the names as Koha stored
/// them, the enrolment fee of the patron type, the state of its payment, and the deposit of the patron type, which
/// staff collect and Minioasis does not record in Koha (brief 030, step 2).
/// </summary>
public sealed record AddPatronResponse(
    string Id,
    string CardNumber,
    string FirstName,
    string LastName,
    decimal EnrolmentFee,
    EnrolmentFeePayment EnrolmentFeePayment,
    decimal Deposit);
