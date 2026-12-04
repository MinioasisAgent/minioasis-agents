namespace Minioasis.Application.Members.Models;

/// <summary>
/// One patron category as the library system holds it. Only a category that is not of the category type "Staff" is
/// a member type (brief 003, part 4).
/// </summary>
/// <param name="Code">The category's code, never empty.</param>
/// <param name="Name">The category's name, which may be missing or empty.</param>
/// <param name="EnrolmentFee">The enrolment fee, 0 when the category has none.</param>
/// <param name="IsStaff">True when the category is of the category type "Staff".</param>
/// <param name="MembershipMonths">
/// The membership length in months, or null when Koha holds no usable value for it (brief 004, part 3).
/// </param>
public sealed record PatronCategory(string Code, string? Name, decimal EnrolmentFee, bool IsStaff, int? MembershipMonths = null);
