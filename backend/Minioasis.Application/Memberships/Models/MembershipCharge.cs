namespace Minioasis.Application.Memberships.Models;

/// <summary>
/// The kind of fee that an upgrade or a renewal charges (brief 029, decision 4).
/// </summary>
public enum MembershipCharge
{
    /// <summary>The amount of an upgrade, charged with the debit type <c>UPGRADE</c>.</summary>
    Upgrade = 1,

    /// <summary>The fee of a renewal, charged with Koha's debit type <c>ACCOUNT_RENEW</c>.</summary>
    Renewal,
}
