namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// The limits that the library system holds for one patron type, from its rules for all libraries and all item types
/// (brief 004, part 3, "How the rules are read for the list").
/// </summary>
/// <param name="Code">The code of the patron type, as the rules name it.</param>
/// <param name="Limits">
/// The seven limits and the fine cap, each null when the rules hold no usable value for it.
/// </param>
public sealed record PatronTypeRuleEntry(string Code, StoredPatronTypeLimits Limits);
