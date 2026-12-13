namespace Minioasis.Application.Memberships.Models;

/// <summary>
/// The write at which a renewal stopped after an earlier write succeeded (brief 029, part 5).
/// </summary>
public enum RenewalStep
{
    /// <summary>The booking of the patron type in the attribute <c>NEXT_TYPE</c>.</summary>
    NextType = 1,

    /// <summary>The change of the expiration date, the renewal date, and, for an expired membership, the patron type.</summary>
    Membership,

    /// <summary>The deletion of the attribute <c>TERMINATED</c> when a terminated patron rejoins (brief 030, part 5).</summary>
    Termination,

    /// <summary>The payment of the charge.</summary>
    Payment,
}
