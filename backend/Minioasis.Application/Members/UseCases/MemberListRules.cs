using Minioasis.Application.Members.Models;

namespace Minioasis.Application.Members.UseCases;

/// <summary>
/// The rule of brief 003, part 3, that decides which patron categories are member types. The rules that every list
/// shares are in <see cref="Shared.UseCases.ListRules"/>.
/// </summary>
internal static class MemberListRules
{
    /// <summary>A member type is a patron category that is not of the category type "Staff".</summary>
    public static IEnumerable<PatronCategory> MemberTypes(IEnumerable<PatronCategory> categories) =>
        categories.Where(category => !category.IsStaff);
}
