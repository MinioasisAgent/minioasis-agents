namespace Minioasis.Application.Memberships.Models;

/// <summary>
/// The state of the payment after an upgrade or a renewal, as in brief 003 (brief 029, part 3).
/// </summary>
public enum MembershipPayment
{
    /// <summary>The amount is 0, and nothing was charged or paid.</summary>
    None = 1,

    /// <summary>The library system confirmed the payment.</summary>
    Recorded,

    /// <summary>The payment was not sent, failed, or its outcome is unknown.</summary>
    NotConfirmed,
}
