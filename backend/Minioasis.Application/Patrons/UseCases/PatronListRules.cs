using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Patrons.UseCases;

/// <summary>
/// The rule of brief 003, part 3, that decides which patron categories are patron types. The rules that every list
/// shares are in <see cref="Shared.UseCases.ListRules"/>.
/// </summary>
internal static class PatronListRules
{
    /// <summary>A patron type is a patron category that is not of the category type "Staff".</summary>
    public static IEnumerable<PatronCategory> PatronTypes(IEnumerable<PatronCategory> categories) =>
        categories.Where(category => !category.IsStaff);
}
