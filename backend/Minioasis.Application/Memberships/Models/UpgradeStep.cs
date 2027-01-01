namespace Minioasis.Application.Memberships.Models;

/// <summary>
/// The write at which an upgrade stopped after its first write succeeded (brief 029, part 5; brief 060, part 5).
/// </summary>
public enum UpgradeStep
{
    /// <summary>The change of the patron type and, from 1 month to 1 year, of the expiration date.</summary>
    PatronType = 1,

    /// <summary>
    /// A write of the deposit: the <c>DEPOSIT</c> charge, before the payment, or the hand-back, after the payment.
    /// </summary>
    Deposit,

    /// <summary>The payment of the fee and the deposit.</summary>
    Payment,
}
