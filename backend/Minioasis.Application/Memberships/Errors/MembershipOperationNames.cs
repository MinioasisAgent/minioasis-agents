namespace Minioasis.Application.Memberships.Errors;

/// <summary>
/// The operation names that the log carries with every failure of the membership capability (brief 029, part 3).
/// </summary>
public static class MembershipOperationNames
{
    public const string ListUpgradeOptions = "membership.list_upgrade_options";
    public const string Upgrade = "membership.upgrade";
    public const string ListRenewalOptions = "membership.list_renewal_options";
    public const string Renew = "membership.renew";
}
