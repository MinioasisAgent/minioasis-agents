using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Results;

namespace Minioasis.Application.Members.Abstractions;

/// <summary>
/// Creates a member in the library system, and records the payment of the enrolment fee. Each request is sent one
/// time and is never repeated (EX-010).
/// </summary>
public interface IAddMemberGateway
{
    /// <summary>
    /// Creates the member and returns it, or the outcome that prevented it. Cancellation by the caller is thrown as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<AddMemberGatewayResult> AddMemberAsync(NewMember member, CancellationToken cancellationToken);

    /// <summary>
    /// Records that the member paid <paramref name="amount"/>, and returns <see cref="EnrolmentFeePayment.Recorded"/>
    /// when the library system confirmed it, otherwise <see cref="EnrolmentFeePayment.NotConfirmed"/>. Cancellation by
    /// the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<EnrolmentFeePayment> RecordEnrolmentFeePaymentAsync(
        MemberId memberId,
        decimal amount,
        CancellationToken cancellationToken);
}
