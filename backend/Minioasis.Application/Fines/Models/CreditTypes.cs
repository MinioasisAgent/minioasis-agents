namespace Minioasis.Application.Fines.Models;

/// <summary>
/// Koha's codes of the credit types that Minioasis records or looks for (brief 022, rule 8; brief 060, part 3; brief
/// 061, part 3).
/// </summary>
public static class CreditTypes
{
    public const string Payment = "PAYMENT";

    /// <summary>A waiver of one charge.</summary>
    public const string Waiver = "WRITEOFF";

    /// <summary>Taken from the deposit.</summary>
    public const string FromDeposit = "FROM_DEPOSIT";

    /// <summary>Settles the deposit of a patron who paid it before the opening.</summary>
    public const string OpeningDeposit = "DEPOSIT_OPENING";

    /// <summary>A hand-back of the deposit did not happen.</summary>
    public const string HandBackReversed = "OUT_REVERSED";

    /// <summary>A donation from the deposit was wrong.</summary>
    public const string DonationReversed = "DONATION_REVERSED";

    /// <summary>A kept deposit was wrong.</summary>
    public const string KeptReversed = "KEPT_REVERSED";
}
