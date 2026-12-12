using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Tests.Memberships.TestDoubles;

/// <summary>Patron types for the tests of brief 029, named so that their order by name is the order written here.</summary>
internal static class MembershipTypes
{
    /// <summary>The yearly type of the first example of part 2, step 3: a fee of 100.00 and a deposit of 50.</summary>
    public static readonly PatronCategory Gold = new("GOLD", "A Gold", 100m, IsStaff: false, MembershipMonths: 12, Deposit: 50);

    /// <summary>The dearer yearly type of the first example: a fee of 150.00 and a deposit of 80.</summary>
    public static readonly PatronCategory Platinum = new("PLAT", "B Platinum", 150m, IsStaff: false, MembershipMonths: 12, Deposit: 80);

    /// <summary>A cheaper yearly type, with a deposit of 30.</summary>
    public static readonly PatronCategory Silver = new("SILVER", "C Silver", 50m, IsStaff: false, MembershipMonths: 12, Deposit: 30);

    /// <summary>The monthly type of the second example: a fee of 10.00, and no deposit in Koha, which counts as 0.</summary>
    public static readonly PatronCategory Monthly = new("MONTH", "D Monthly", 10m, IsStaff: false, MembershipMonths: 1);

    /// <summary>A type whose membership length is not usable (brief 028, rule 2).</summary>
    public static readonly PatronCategory Unusable = new("ODD", "E Odd", 500m, IsStaff: false, MembershipMonths: 2);

    /// <summary>A category of the type "Staff", which is no patron type.</summary>
    public static readonly PatronCategory Staff = new("STAFF", "F Staff", 900m, IsStaff: true, MembershipMonths: 12);

    public static PatronCategory[] All => [Gold, Platinum, Silver, Monthly, Unusable, Staff];
}
