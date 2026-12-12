namespace Minioasis.Application.Shared.Models;

/// <summary>
/// One filled text field of an advanced search: a record matches when every word is contained in that one field,
/// without regard to letter case (brief 025, part 3, rule 1).
/// </summary>
/// <typeparam name="TField">The fields of the search.</typeparam>
/// <param name="Field">The field.</param>
/// <param name="Words">The words, split at white space; at least one.</param>
public sealed record SearchTextCondition<TField>(TField Field, IReadOnlyList<string> Words)
    where TField : struct, Enum;
