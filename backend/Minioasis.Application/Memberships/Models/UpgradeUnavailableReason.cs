namespace Minioasis.Application.Memberships.Models;

/// <summary>
/// Why no upgrade is possible for a patron (brief 029, part 2, step 2).
/// </summary>
public enum UpgradeUnavailableReason
{
    /// <summary>The membership has expired.</summary>
    Expired = 1,

    /// <summary>Another patron type is booked from a later date (rule 8).</summary>
    TypeBooked,
}
