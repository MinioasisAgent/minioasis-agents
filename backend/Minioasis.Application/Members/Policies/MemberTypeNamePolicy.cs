namespace Minioasis.Application.Members.Policies;

/// <summary>
/// Decides whether a member type already has a name (brief 004, part 3, "Add", step 1).
/// </summary>
public static class MemberTypeNamePolicy
{
    /// <summary>
    /// True when one of <paramref name="memberTypeNames"/> equals <paramref name="name"/> after the white space around
    /// each is removed, compared without regard to letter case by ordinal comparison.
    /// </summary>
    /// <param name="name">The name of the new member type.</param>
    /// <param name="memberTypeNames">
    /// The names of the existing member types as the list of member types shows them (brief 003): only categories that
    /// are not of the type "Staff", and the code in place of a name that Koha does not hold.
    /// </param>
    public static bool IsTaken(string name, IEnumerable<string> memberTypeNames)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(memberTypeNames);

        var trimmed = name.Trim();
        return memberTypeNames.Any(existing => string.Equals(existing.Trim(), trimmed, StringComparison.OrdinalIgnoreCase));
    }
}
