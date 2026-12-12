using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Results;

namespace Minioasis.Application.Patrons.Abstractions;

/// <summary>
/// Creates a patron in the library system, and records the payment of the enrolment fee. Each request is sent one
/// time and is never repeated (EX-010).
/// </summary>
public interface IAddPatronGateway
{
    /// <summary>
    /// Creates the patron with the dates of <paramref name="membership"/>, and returns it, or the outcome that prevented
    /// it. Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<AddPatronGatewayResult> AddPatronAsync(
        NewPatron patron,
        PatronMembership membership,
        CancellationToken cancellationToken);

    /// <summary>
    /// Records that the patron paid <paramref name="amount"/>, and returns <see cref="EnrolmentFeePayment.Recorded"/>
    /// when the library system confirmed it, otherwise <see cref="EnrolmentFeePayment.NotConfirmed"/>. Cancellation by
    /// the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<EnrolmentFeePayment> RecordEnrolmentFeePaymentAsync(
        PatronId patronId,
        decimal amount,
        CancellationToken cancellationToken);
}
