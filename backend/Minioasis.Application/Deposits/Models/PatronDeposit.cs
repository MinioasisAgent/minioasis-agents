using Minioasis.Application.Deposits.Errors;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Deposits.Models;

/// <summary>
/// One patron's deposit, and the corrections of the patron's entries, as the patron's account gives them (brief 060,
/// rules 1 and 6; brief 061, rules 2 and 5).
/// </summary>
/// <param name="charges">What <see cref="Fines.Abstractions.IPatronAccountGateway.ListLedgerChargesAsync"/> returns.</param>
/// <param name="credits">What <see cref="Fines.Abstractions.IPatronAccountGateway.ListLedgerCreditsAsync"/> returns.</param>
internal sealed class PatronDeposit(IReadOnlyList<AccountCharge> charges, IReadOnlyList<AccountCredit> credits)
{
    /// <summary>
    /// The number of the entry that each correcting entry names, with the amount of the correcting entry. Only these
    /// types are read (rule 2): a typed reason of a waiver or of a kept deposit can begin in the same way.
    /// </summary>
    private readonly ILookup<int?, decimal> corrections = charges
        .Where(charge => charge.DebitType is DebitTypes.PaymentReversed or DebitTypes.WaiverReversed or DebitTypes.Deposit)
        .Select(charge => (Entry: CorrectionNote.EntryOf(charge.Note), charge.Amount))
        .Concat(credits
            .Where(credit => credit.CreditType == CreditTypes.FromDeposit || IsReversal(credit))
            .Select(credit => (Entry: CorrectionNote.EntryOf(credit.Note), credit.Amount)))
        .ToLookup(correction => correction.Entry, correction => correction.Amount);

    /// <summary>
    /// The deposit held (brief 060, rule 1): what was paid of the <c>DEPOSIT</c> charges, minus every
    /// <c>FROM_DEPOSIT</c> credit, rounded to two decimal places.
    /// </summary>
    public decimal Held
    {
        get;
    } = FinesRules.Round(
        charges.Where(charge => charge.DebitType == DebitTypes.Deposit).Sum(charge => charge.Amount - charge.Owed)
        - credits.Where(credit => credit.CreditType == CreditTypes.FromDeposit).Sum(credit => credit.Amount));

    /// <summary>
    /// What the patron still owes of the <c>DEPOSIT</c> charges, without <see cref="UnfinishedCorrections"/> (brief 061,
    /// rule 5), rounded to two decimal places.
    /// </summary>
    public decimal Unpaid
    {
        get;
    } = FinesRules.Round(
        charges.Where(charge => charge.DebitType == DebitTypes.Deposit && CorrectionNote.EntryOf(charge.Note) is null).Sum(charge => charge.Owed));

    /// <summary>
    /// Each <c>DEPOSIT_OUT</c>, <c>DONATION</c>, or <c>DEPOSIT_KEPT</c> charge that waits for its credit.
    /// </summary>
    public IReadOnlyList<AccountCharge> Unsettled
    {
        get;
    } =
        [.. charges.Where(charge => FinesRules.LeavesDeposit(charge.DebitType) && FinesRules.Round(charge.Owed) > 0m)];

    /// <summary>
    /// Each <c>DEPOSIT</c> charge of a correction that waits for its credit, the oldest first (brief 061, rule 5).
    /// </summary>
    public IReadOnlyList<AccountCharge> UnfinishedCorrections
    {
        get;
    } =
    [
        .. charges
            .Where(charge => charge.DebitType == DebitTypes.Deposit
                && CorrectionNote.EntryOf(charge.Note) is not null
                && FinesRules.Round(charge.Owed) > 0m)
            .OrderBy(charge => charge.Id),
    ];

    /// <summary>
    /// Brief 060, rule 6, and brief 061, rule 5: a deposit movement or a correction stopped half-way, because a charge
    /// waits for its credit, or because a terminated patron still has a deposit held.
    /// </summary>
    public bool IsUnfinished(bool terminated) =>
        Unsettled.Count > 0 || UnfinishedCorrections.Count > 0 || (terminated && Held > 0m);

    /// <summary>
    /// The refusal of an action that a terminated patron cannot have, in the order of brief 060, part 3:
    /// <c>deposits.unfinished</c>, <c>patrons.terminated</c>, and <c>deposits.unpaid</c>; or <c>null</c> when none
    /// applies.
    /// </summary>
    public ApplicationErrorDefinition? Refusal(bool terminated) =>
        IsUnfinished(terminated) ? DepositErrorDefinitions.Unfinished
        : terminated ? PatronErrorDefinitions.Terminated
        : Unpaid > 0m ? DepositErrorDefinitions.Unpaid
        : null;

    /// <summary>
    /// The patron's deposit charge or correcting charge with this number, or <c>null</c> when the patron has none.
    /// </summary>
    public AccountCharge? Charge(int id) => charges.FirstOrDefault(charge => charge.Id == id);

    /// <summary>Whether a correcting entry names the entry <paramref name="id"/> (brief 061, rule 2).</summary>
    public bool IsCorrected(int id) => corrections.Contains(id);

    /// <summary>The sum of the corrections of the entry <paramref name="id"/>, not rounded.</summary>
    public decimal CorrectedAmount(int id) => corrections[id].Sum();

    /// <summary>Whether the entry <paramref name="id"/> has its <c>OUT_REVERSED</c>, <c>DONATION_REVERSED</c>, or <c>KEPT_REVERSED</c> credit.</summary>
    public bool HasReversingCredit(int id) =>
        credits.Any(credit => IsReversal(credit) && CorrectionNote.EntryOf(credit.Note) == id);

    private static bool IsReversal(AccountCredit credit) =>
        credit.CreditType is CreditTypes.HandBackReversed or CreditTypes.DonationReversed or CreditTypes.KeptReversed;
}
