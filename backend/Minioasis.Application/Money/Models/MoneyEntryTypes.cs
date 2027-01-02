using Minioasis.Application.Fines.Models;

namespace Minioasis.Application.Money.Models;

/// <summary>
/// Koha's types of the entries that the page "Money" reads (brief 061, rule 7). No code is
/// both a charge and a credit.
/// </summary>
public static class MoneyEntryTypes
{
    /// <summary>The types of the charges.</summary>
    public static readonly IReadOnlyList<string> Charges =
    [
        DebitTypes.Deposit, DebitTypes.DepositOut, DebitTypes.Donation, DebitTypes.DepositKept,
        DebitTypes.PaymentReversed, DebitTypes.WaiverReversed,
    ];

    /// <summary>The types of the credits.</summary>
    public static readonly IReadOnlyList<string> Credits =
    [
        CreditTypes.Payment, CreditTypes.Waiver, CreditTypes.FromDeposit, CreditTypes.OpeningDeposit,
        CreditTypes.HandBackReversed, CreditTypes.DonationReversed, CreditTypes.KeptReversed,
    ];

    public static readonly IReadOnlyList<string> All = [.. Charges, .. Credits];

    /// <summary>The types that change the deposit held (rule 8).</summary>
    public static readonly IReadOnlyList<string> DepositMovements = [DebitTypes.Deposit, CreditTypes.FromDeposit];
}
