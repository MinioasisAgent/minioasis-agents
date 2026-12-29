using Minioasis.Application.Fines.Models;
using System.Globalization;

namespace Minioasis.Application.Fines.UseCases;

/// <summary>
/// The rules that the fines operations share (brief 022, part 3): rounding, the kinds of rule 8, and the charges still
/// on loan of brief 037, rule 2.
/// </summary>
internal static class FinesRules
{
    /// <summary>Koha's status of an overdue fine whose book has not been returned (brief 037, decision 1).</summary>
    private const string UnreturnedStatus = "UNRETURNED";

    private const string WaiverKind = "waiver";

    /// <summary>An amount rounded to two decimal places, halves away from zero (rule 2).</summary>
    public static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    /// <summary>An amount as staff see it: two decimal places and no currency sign (part 2).</summary>
    public static string Format(decimal amount) => Round(amount).ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>The kind of a charge, from Koha's debit type (rule 8; brief 029, decision 4).</summary>
    public static string ChargeKind(string? debitType) => debitType switch
    {
        "OVERDUE" => "overdue",
        "LOST" => "lost",
        "ACCOUNT" => "enrolment",
        "ACCOUNT_RENEW" => "membership_renewal",
        "UPGRADE" => "membership_upgrade",
        "PROCESSING" => "processing",
        not null when debitType.StartsWith("RENT", StringComparison.Ordinal) => "rental",
        _ => "other",
    };

    /// <summary>The kind of a credit, from Koha's credit type (rule 8).</summary>
    public static string CreditKind(string? creditType) => creditType switch
    {
        "PAYMENT" => "payment",
        "WRITEOFF" or "FORGIVEN" => WaiverKind,
        _ => "other",
    };

    /// <summary>
    /// The reason of a waiver, which is Koha's note of the credit, trimmed; <c>null</c> when that is empty, and for every
    /// credit that is not a waiver (rule 8).
    /// </summary>
    public static string? WaiverReason(AccountCredit credit) =>
        CreditKind(credit.CreditType) == WaiverKind && credit.Note?.Trim() is { Length: > 0 } reason ? reason : null;

    /// <summary>
    /// Brief 037, rule 2: a charge is still on loan, the fine of a book not yet returned that Koha's nightly job raises,
    /// exactly when Koha's status of the debit is <c>UNRETURNED</c> and the debit names a loan.
    /// </summary>
    public static bool IsStillOnLoan(string? status, int? checkoutId) =>
        string.Equals(status, UnreturnedStatus, StringComparison.Ordinal) && checkoutId is not null;

    /// <summary>
    /// Brief 037, part 3: the owed amounts of the charges that are not still on loan (rule 2), which a payment takes;
    /// not rounded.
    /// </summary>
    public static decimal Payable(PatronAccount account) =>
        account.OwedCharges
            .Where(charge => charge.Owed > 0m && !IsStillOnLoan(charge.Status, charge.CheckoutId))
            .Sum(charge => charge.Owed);
}
