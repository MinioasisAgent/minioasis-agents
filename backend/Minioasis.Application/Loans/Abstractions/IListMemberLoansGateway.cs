using Minioasis.Application.Loans.Results;
using Minioasis.Application.Members.Models;

namespace Minioasis.Application.Loans.Abstractions;

/// <summary>
/// Reads a member's current loans from the library system.
/// </summary>
public interface IListMemberLoansGateway
{
    /// <summary>
    /// Returns every current loan of the member and no returned one, in any order, or the outcome that prevented it.
    /// Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<ListMemberLoansGatewayResult> ListMemberLoansAsync(MemberId memberId, CancellationToken cancellationToken);
}
