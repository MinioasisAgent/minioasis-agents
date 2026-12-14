namespace Minioasis.Application.Titles.Models;

/// <summary>
/// One filled list field of an advanced title search, after the list was searched: a title matches when the field's
/// place holds one of the entries' numbers (brief 032, part 3).
/// </summary>
/// <param name="Field">The field.</param>
/// <param name="EntryIds">The numbers of the matching entries, at least one and at most 100 (brief 032, decision 7).</param>
public sealed record TitleListCondition(TitleListField Field, IReadOnlyList<int> EntryIds);
