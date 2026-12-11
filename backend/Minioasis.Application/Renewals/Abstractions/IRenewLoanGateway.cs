using Minioasis.Application.Loans.Models;
using Minioasis.Application.Renewals.Results;

namespace Minioasis.Application.Renewals.Abstractions;

/// <summary>
/// Renews a loan in the library system.
/// </summary>
public interface IRenewLoanGateway
{
    /// <summary>
    /// Renews the loan with one write, without a due date, an override, or any other choice, so that the library system's
    /// rules decide the new due date and whether the renewal is allowed (brief 021, rule 7). The write is never repeated
    /// (rule 11). Returns the renewed due date-time and count, or the outcome that prevented the renewal. Cancellation by
    /// the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<RenewLoanGatewayResult> RenewLoanAsync(LoanId loanId, CancellationToken cancellationToken);
}
