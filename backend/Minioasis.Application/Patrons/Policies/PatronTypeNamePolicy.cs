namespace Minioasis.Application.Patrons.Policies;

/// <summary>
/// Decides whether a patron type already has a name (brief 004, part 3, "Add", step 1).
/// </summary>
public static class PatronTypeNamePolicy
{
    /// <summary>
    /// True when one of <paramref name="patronTypeNames"/> equals <paramref name="name"/> after the white space around
    /// each is removed, compared without regard to letter case by ordinal comparison.
    /// </summary>
    /// <param name="name">The name of the new patron type.</param>
    /// <param name="patronTypeNames">
    /// The names of the existing patron types as the list of patron types shows them (brief 003): only categories that
    /// are not of the type "Staff", and the code in place of a name that Koha does not hold.
    /// </param>
    public static bool IsTaken(string name, IEnumerable<string> patronTypeNames)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(patronTypeNames);

        var trimmed = name.Trim();
        return patronTypeNames.Any(existing => string.Equals(existing.Trim(), trimmed, StringComparison.OrdinalIgnoreCase));
    }
}
