namespace Minioasis.Application.Memberships.Models;

/// <summary>
/// The write at which a renewal stopped after an earlier write succeeded (brief 029, part 5; brief 060, part 5).
/// </summary>
public enum RenewalStep
{
    /// <summary>The booking of the patron type in the attribute <c>NEXT_TYPE</c>.</summary>
    NextType = 1,

    /// <summary>The change of the expiration date, the renewal date, and, for an expired membership, the patron type.</summary>
    Membership,

    /// <summary>The deletion of the attribute <c>TERMINATED</c> when a terminated patron rejoins (brief 030, part 5).</summary>
    Termination,

    /// <summary>
    /// A write of the deposit: the <c>DEPOSIT</c> charge, before the payment, or the hand-back, after the payment.
    /// </summary>
    Deposit,

    /// <summary>The payment of the fee and the deposit.</summary>
    Payment,
}
