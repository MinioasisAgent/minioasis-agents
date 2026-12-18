namespace Minioasis.Application.Shared.UseCases;

/// <summary>
/// The rules that the lists read from the library system share (brief 003, part 3; brief 013, part 3): the name of an
/// entry without one, and the order of a list.
/// </summary>
internal static class ListRules
{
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
}
