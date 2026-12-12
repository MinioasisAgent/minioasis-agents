namespace Minioasis.Application.Memberships.Models;

/// <summary>
/// The write at which an upgrade stopped after the charge was recorded (brief 029, part 5).
/// </summary>
public enum UpgradeStep
{
    /// <summary>The change of the patron type and, from 1 month to 1 year, of the expiration date.</summary>
    PatronType = 1,

    /// <summary>The payment of the charge.</summary>
    Payment,
}
