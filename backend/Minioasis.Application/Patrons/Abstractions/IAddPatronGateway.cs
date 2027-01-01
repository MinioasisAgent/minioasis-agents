using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Patrons.Abstractions;

/// <summary>
/// Creates a patron in the library system, and records the payment of the enrolment fee and the deposit. Each request
/// is sent one time and is never repeated (EX-010).
/// </summary>
public interface IAddPatronGateway
{
    /// <summary>
    /// Creates the patron with the dates of <paramref name="membership"/> and with <paramref name="paidFee"/> as the fee
    /// paid (brief 029, rule 11), and returns it, or the outcome that prevented it. A failure of Koha is thrown as
    /// <see cref="KohaFailedException"/>, and cancellation by the caller as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<AddPatronGatewayResult> AddPatronAsync(
        NewPatron patron,
        PatronMembership membership,
        PaidFee paidFee,
        CancellationToken cancellationToken);

    /// <summary>
    /// Records that the patron paid <paramref name="amount"/> for the charges <paramref name="chargeIds"/> (brief 060,
    /// rule 2), and returns <see cref="EnrolmentFeePayment.Recorded"/> when the library system confirmed it, otherwise
    /// <see cref="EnrolmentFeePayment.NotConfirmed"/>, also when Koha fails: the patron exists by then, so a failure of
    /// this step does not fail the add (brief 003, part 8). Cancellation by the caller is thrown as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<EnrolmentFeePayment> RecordEnrolmentFeePaymentAsync(
        PatronId patronId,
        decimal amount,
        IReadOnlyList<int> chargeIds,
        CancellationToken cancellationToken);
}
