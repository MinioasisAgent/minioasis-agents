using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Members.UseCases;

/// <summary>
/// The rules that the lists of the member capability share (brief 003, part 3): which categories are member types,
/// the name of an entry without one, the order of a list, and the error of a failed read.
/// </summary>
internal static class MemberListRules
{
    /// <summary>A member type is a patron category that is not of the category type "Staff".</summary>
    public static IEnumerable<PatronCategory> MemberTypes(IEnumerable<PatronCategory> categories) =>
        categories.Where(category => !category.IsStaff);

    /// <summary>An entry whose name is missing or empty has its code as its name.</summary>
    public static string NameOrCode(string? name, string code) => string.IsNullOrEmpty(name) ? code : name;

    /// <summary>
    /// Orders by name, compared without regard to letter case by ordinal comparison, then by code, by ordinal
    /// comparison.
    /// </summary>
    public static IReadOnlyList<TEntry> Ordered<TEntry>(
        IEnumerable<TEntry> entries,
        Func<TEntry, string> name,
        Func<TEntry, string> code) =>
        [.. entries.OrderBy(name, StringComparer.OrdinalIgnoreCase).ThenBy(code, StringComparer.Ordinal)];

    public static ApplicationErrorDefinition ErrorOf(ListOutcome outcome) => outcome switch
    {
        ListOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
        ListOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
        ListOutcome.Unavailable => KohaErrorDefinitions.Unavailable,
        _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {outcome}."),
    };
}
