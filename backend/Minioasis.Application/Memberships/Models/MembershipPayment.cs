namespace Minioasis.Application.Memberships.Models;

/// <summary>
/// The state of the one payment of the fee and the deposit after an upgrade or a renewal, as in brief 003 (brief 029,
/// part 3; brief 060, rule 2).
/// </summary>
public enum MembershipPayment
{
    /// <summary>Neither a fee nor a deposit is collected, so no payment is due.</summary>
    None = 1,

    /// <summary>The library system confirmed the payment.</summary>
    Recorded,

    /// <summary>The payment was not sent, failed, or its outcome is unknown.</summary>
    NotConfirmed,
}
