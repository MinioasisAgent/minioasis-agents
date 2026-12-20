using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.LostLoans.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.LostLoans.Abstractions;

/// <summary>
/// The reads and the three writes of marking a loan lost (brief 039, part 3). Each write is sent one time and is never
/// repeated (rule 5; EX-010), and any answer other than its success status is a failure. A failure of Koha is thrown as
/// <see cref="KohaFailedException"/>, and cancellation by the caller as <see cref="OperationCanceledException"/>.
/// </summary>
public interface ILostLoanGateway
{
    /// <summary>Returns every current hold of the title (rule 4).</summary>
    Task<IReadOnlyList<TitleHold>> ListTitleHoldsAsync(TitleId titleId, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the account line numbers of the patron's <c>LOST</c> charges that name the loan, whatever they still owe
    /// (rule 5).
    /// </summary>
    Task<IReadOnlyList<int>> ListLostChargesAsync(PatronId patronId, LoanId loanId, CancellationToken cancellationToken);

    /// <summary>Write A: records a <c>LOST</c> charge of <paramref name="amount"/> for the loan of the copy.</summary>
    Task AddLostChargeAsync(
        PatronId patronId,
        LoanId loanId,
        ItemId itemId,
        decimal amount,
        CancellationToken cancellationToken);

    /// <summary>Write B: returns the copy, which ends its loan.</summary>
    Task ReturnCopyAsync(ItemId itemId, CancellationToken cancellationToken);

    /// <summary>Write C: gives the copy of the title the lost status.</summary>
    Task MarkCopyLostAsync(TitleId titleId, ItemId itemId, CancellationToken cancellationToken);
}
