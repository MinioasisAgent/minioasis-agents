using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Patrons.Responses;

/// <summary>
/// The patron that was added: the Koha number as a decimal string, the card number and the names as Koha stored
/// them, the enrolment fee of the patron type, and the state of its payment.
/// </summary>
public sealed record AddPatronResponse(
    string Id,
    string CardNumber,
    string FirstName,
    string LastName,
    decimal EnrolmentFee,
    EnrolmentFeePayment EnrolmentFeePayment);
