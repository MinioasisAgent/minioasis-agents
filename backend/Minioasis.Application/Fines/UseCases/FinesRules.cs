using Minioasis.Application.Fines.Models;
using System.Globalization;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// The rules that the fines operations share (brief 022, part 3): rounding, the kinds of rule 8, the charges still on
/// loan of brief 037, rule 2, the deposit entries of brief 060, and the correcting entries of brief 061.
/// </summary>
internal static class FinesRules
{
    /// <summary>Koha's status of an overdue fine whose book has not been returned (brief 037, decision 1).</summary>
    private const string UnreturnedStatus = "UNRETURNED";

    private const string WaiverKind = "waiver";

    /// <summary>The most characters of a reason after trimming (brief 022, decision 13; brief 061, part 3).</summary>
    private const int MaxReasonLength = 200;

    /// <summary>An amount rounded to two decimal places, halves away from zero (rule 2).</summary>
    public static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    /// <summary>An amount as staff see it: two decimal places and no currency sign (part 2).</summary>
    public static string Format(decimal amount) => Round(amount).ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>
    /// The reason that staff typed, trimmed, or <c>null</c> when it is missing, or empty or longer than 200 characters
    /// after trimming.
    /// </summary>
    public static string? TypedReason(string? text) =>
        text?.Trim() is { Length: >= 1 and <= MaxReasonLength } reason ? reason : null;

    /// <summary>
    /// The kind of a charge, from Koha's debit type (rule 8; brief 029, decision 4; briefs 060 and 061, part 3).
    /// </summary>
    public static string ChargeKind(string? debitType) => debitType switch
    {
        "OVERDUE" => "overdue",
        "LOST" => "lost",
        DebitTypes.Enrolment => "enrolment",
        DebitTypes.Renewal => "membership_renewal",
        DebitTypes.Upgrade => "membership_upgrade",
        "PROCESSING" => "processing",
        DebitTypes.Deposit => "deposit_collected",
        DebitTypes.DepositOut => "deposit_handed_back",
        DebitTypes.Donation => "donation",
        DebitTypes.DepositKept => "deposit_kept",
        DebitTypes.PaymentReversed => "payment_reversed",
        DebitTypes.WaiverReversed => "waiver_reversed",
        not null when debitType.StartsWith("RENT", StringComparison.Ordinal) => "rental",
        _ => "other",
    };

    /// <summary>The kind of a credit, from Koha's credit type (rule 8; briefs 060 and 061, part 3).</summary>
    public static string CreditKind(string? creditType) => creditType switch
    {
        CreditTypes.Payment => "payment",
        CreditTypes.Waiver or "FORGIVEN" => WaiverKind,
        CreditTypes.FromDeposit => "from_deposit",
        CreditTypes.OpeningDeposit => "opening_deposit",
        CreditTypes.HandBackReversed => "hand_back_reversed",
        CreditTypes.DonationReversed => "donation_reversed",
        CreditTypes.KeptReversed => "deposit_kept_reversed",
        _ => "other",
    };

    /// <summary>
    /// The reason of a waiver, or the note of a correcting credit, which is Koha's note of the credit, trimmed;
    /// <c>null</c> when that is empty, and for every other credit (rule 8; brief 061, part 3).
    /// </summary>
    public static string? CreditReason(AccountCredit credit)
    {
        var isShown = CreditKind(credit.CreditType) == WaiverKind
            || credit.CreditType is CreditTypes.HandBackReversed or CreditTypes.DonationReversed or CreditTypes.KeptReversed
            || (credit.CreditType == CreditTypes.FromDeposit && CorrectionNote.EntryOf(credit.Note) is not null);
        return isShown && credit.Note?.Trim() is { Length: > 0 } reason ? reason : null;
    }

    /// <summary>
    /// The note of a charge that staff see: the calculation of an upgrade fee, the broken rule of a kept deposit, or the
    /// note of a correcting charge, trimmed; <c>null</c> when that is empty, and for every other charge (brief 060,
    /// part 3; brief 061, part 3).
    /// </summary>
    public static string? ChargeNote(AccountCharge charge)
    {
        var isShown = charge.DebitType is DebitTypes.Upgrade or DebitTypes.DepositKept or DebitTypes.PaymentReversed or DebitTypes.WaiverReversed
            || (charge.DebitType == DebitTypes.Deposit && CorrectionNote.EntryOf(charge.Note) is not null);
        return isShown && charge.Note?.Trim() is { Length: > 0 } note ? note : null;
    }

    /// <summary>
    /// Whether the charge takes money out of the deposit, so that only a <c>FROM_DEPOSIT</c> credit, or the credit
    /// that reverses it (brief 061, rule 3), settles it and never a payment (brief 060, rule 8).
    /// </summary>
    public static bool LeavesDeposit(string? debitType) =>
        debitType is DebitTypes.DepositOut or DebitTypes.Donation or DebitTypes.DepositKept;

    /// <summary>Whether the charge is a deposit entry, which cannot be waived (brief 060, part 3).</summary>
    public static bool IsDepositEntry(string? debitType) => debitType == DebitTypes.Deposit || LeavesDeposit(debitType);

    /// <summary>
    /// Brief 037, rule 2: a charge is still on loan, the fine of a book not yet returned that Koha's nightly job raises,
    /// exactly when Koha's status of the debit is <c>UNRETURNED</c> and the debit names a loan.
    /// </summary>
    public static bool IsStillOnLoan(string? status, int? checkoutId) =>
        string.Equals(status, UnreturnedStatus, StringComparison.Ordinal) && checkoutId is not null;

    /// <summary>
    /// Whether a payment takes the charge: it owes something, it is not still on loan (brief 037, rule 2), and it does
    /// not take money out of the deposit (brief 060, rule 8).
    /// </summary>
    public static bool IsPayable(decimal owed, string? debitType, string? status, int? checkoutId) =>
        owed > 0m && !IsStillOnLoan(status, checkoutId) && !LeavesDeposit(debitType);

    /// <summary>Brief 037, part 3: the owed amounts of the charges that a payment takes; not rounded.</summary>
    public static decimal Payable(PatronAccount account) =>
        account.OwedCharges
            .Where(charge => IsPayable(charge.Owed, charge.DebitType, charge.Status, charge.CheckoutId))
            .Sum(charge => charge.Owed);
}
