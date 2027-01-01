using Minioasis.Application.Fines.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;

namespace Minioasis.Application.Fines.Abstractions;

/// <summary>
/// Reads a patron's account from the library system, and records charges, payments, waivers, and deposit entries in it
/// (briefs 022, 029, 060, and 061, part 3). Each write is sent one time and is never repeated (EX-010). A failure of Koha is
/// thrown as <see cref="KohaFailedException"/>, and cancellation by the caller as
/// <see cref="OperationCanceledException"/>.
/// </summary>
public interface IPatronAccountGateway
{
    /// <summary>Returns the totals of the patron's account.</summary>
    Task<PatronAccount> ReadAccountAsync(PatronId patronId, CancellationToken cancellationToken);

    /// <summary>
    /// Returns one page of the patron's charges, the largest owed amount first, then the newest, then the highest
    /// account line number, in the library system's order, with the book that each names (rule 8) and the loan that each
    /// comes from (rule 9).
    /// </summary>
    Task<ListedPage<AccountCharge>> ListChargesAsync(
        PatronId patronId,
        ListPage page,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns one page of the patron's credits, the newest first, then the highest account line number, in the
    /// library system's order (rule 8).
    /// </summary>
    Task<ListedPage<AccountCredit>> ListCreditsAsync(
        PatronId patronId,
        ListPage page,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns the patron's own charge, without its book, or <c>null</c> when the patron has no charge with this number
    /// (rule 5).
    /// </summary>
    Task<AccountCharge?> ReadChargeAsync(
        PatronId patronId,
        ChargeId chargeId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns every charge of the patron that still owes something, without its book, in one read (brief 037, rule 5).
    /// </summary>
    Task<IReadOnlyList<AccountCharge>> ListOwedChargesAsync(
        PatronId patronId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns every overdue fine of the patron whose book has not been returned (Koha's type <c>OVERDUE</c> and status
    /// <c>UNRETURNED</c>), without its book, in one read (brief 051, rule 4).
    /// </summary>
    Task<IReadOnlyList<AccountCharge>> ListUnreturnedFinesAsync(
        PatronId patronId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns the patron's own credit, or <c>null</c> when the patron has no credit with this number (brief 061, part 3).
    /// </summary>
    Task<AccountCredit?> ReadCreditAsync(
        PatronId patronId,
        ChargeId creditId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns every <c>DEPOSIT</c>, <c>DEPOSIT_OUT</c>, <c>DONATION</c>, <c>DEPOSIT_KEPT</c>, <c>PAYMENT_REVERSED</c>, and
    /// <c>WAIVER_REVERSED</c> charge of the patron, owed or settled, without its book, in one read (brief 060, rules 1
    /// and 6; brief 061, rule 2).
    /// </summary>
    Task<IReadOnlyList<AccountCharge>> ListLedgerChargesAsync(
        PatronId patronId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Returns every <c>FROM_DEPOSIT</c>, <c>OUT_REVERSED</c>, <c>DONATION_REVERSED</c>, and <c>KEPT_REVERSED</c> credit of
    /// the patron, in one read (brief 060, rule 1; brief 061, rule 2).
    /// </summary>
    Task<IReadOnlyList<AccountCredit>> ListLedgerCreditsAsync(
        PatronId patronId,
        CancellationToken cancellationToken);

    /// <summary>
    /// Charges the patron <paramref name="amount"/> with the debit type <paramref name="debitType"/>, one of
    /// <see cref="DebitTypes"/>, and returns the number of the new charge (brief 029, rules 5 and 7; brief 060, rules 2
    /// to 5; brief 061, rules 3 and 4). The <paramref name="note"/>, or <c>null</c> for none, may name a person, so it is never logged.
    /// </summary>
    Task<int> AddChargeAsync(
        PatronId patronId,
        string debitType,
        decimal amount,
        string? note,
        CancellationToken cancellationToken);

    /// <summary>
    /// Records one <c>FROM_DEPOSIT</c> credit of <paramref name="amount"/>, which the library system sets against the
    /// charges <paramref name="chargeIds"/> (brief 060, rules 3 and 5).
    /// </summary>
    Task TakeFromDepositAsync(
        PatronId patronId,
        decimal amount,
        IReadOnlyList<int> chargeIds,
        CancellationToken cancellationToken);

    /// <summary>
    /// Records one credit of the type <paramref name="creditType"/>, one of <see cref="CreditTypes"/>, and of
    /// <paramref name="amount"/>, set against the one charge <paramref name="chargeId"/>, with <paramref name="note"/>
    /// (brief 061, rules 2 to 5). The note may name a person, so it is never logged.
    /// </summary>
    Task CreditChargeAsync(
        PatronId patronId,
        string creditType,
        decimal amount,
        int chargeId,
        string note,
        CancellationToken cancellationToken);

    /// <summary>
    /// Records one payment of <paramref name="amount"/>, which the library system sets against exactly the charges
    /// <paramref name="chargeIds"/> (brief 037, rule 5; brief 060, rules 2 and 5).
    /// </summary>
    Task PayChargesAsync(
        PatronId patronId,
        decimal amount,
        IReadOnlyList<int> chargeIds,
        CancellationToken cancellationToken);

    /// <summary>
    /// Records one waiver of <paramref name="amount"/>, set against the one charge <paramref name="chargeId"/>, with
    /// <paramref name="reason"/> as its note (rule 5). The reason may name a person, so it is never logged.
    /// </summary>
    Task WaiveAsync(
        PatronId patronId,
        ChargeId chargeId,
        decimal amount,
        string reason,
        CancellationToken cancellationToken);
}
