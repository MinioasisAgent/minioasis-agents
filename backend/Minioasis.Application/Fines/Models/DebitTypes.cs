namespace Minioasis.Application.Fines.Models;

/// <summary>
/// Koha's codes of the debit types that Minioasis records or looks for (brief 022, rule 8; brief 029, decision 4; brief
/// 060, part 3; brief 061, part 3).
/// </summary>
public static class DebitTypes
{
    /// <summary>The enrolment fee, which Koha charges when it creates a patron.</summary>
    public const string Enrolment = "ACCOUNT";

    public const string Renewal = "ACCOUNT_RENEW";

    public const string Upgrade = "UPGRADE";

    /// <summary>Deposit collected from the patron, which a payment settles.</summary>
    public const string Deposit = "DEPOSIT";

    /// <summary>Deposit handed back to the patron.</summary>
    public const string DepositOut = "DEPOSIT_OUT";

    /// <summary>A donation from the deposit.</summary>
    public const string Donation = "DONATION";

    /// <summary>A deposit that the library kept after broken rules.</summary>
    public const string DepositKept = "DEPOSIT_KEPT";

    /// <summary>A payment, or a part of it, was not received or was given back, so the patron owes it again.</summary>
    public const string PaymentReversed = "PAYMENT_REVERSED";

    /// <summary>A waiver was wrong, so the patron owes its amount again.</summary>
    public const string WaiverReversed = "WAIVER_REVERSED";
}
