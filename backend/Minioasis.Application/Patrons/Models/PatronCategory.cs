namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// One patron category as the library system holds it. Only a category that is not of the category type "Staff" is
/// a patron type (brief 003, part 4).
/// </summary>
/// <param name="Code">The category's code, never empty.</param>
/// <param name="Name">The category's name, which may be missing or empty.</param>
/// <param name="EnrolmentFee">The enrolment fee, 0 when the category has none.</param>
/// <param name="IsStaff">True when the category is of the category type "Staff".</param>
/// <param name="MembershipMonths">
/// The membership length in months, or null when Koha holds no usable value for it (brief 004, part 3).
/// </param>
/// <param name="Deposit">
/// The deposit: the category's checkout charge limit, or null when Koha holds none, which counts as 0 (brief 030, rule 1).
/// </param>
public sealed record PatronCategory(
    string Code,
    string? Name,
    decimal EnrolmentFee,
    bool IsStaff,
    int? MembershipMonths = null,
    int? Deposit = null)
{
    /// <summary>The deposit that the rules of brief 030 use: 0 when Koha holds none.</summary>
    public int DepositOrZero => Deposit ?? 0;
}
