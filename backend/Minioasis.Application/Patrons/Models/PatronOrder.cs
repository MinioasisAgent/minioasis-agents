namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// The order of a list of patrons (brief 016, part 3, rule 3).
/// </summary>
public enum PatronOrder
{
    /// <summary>By Koha number, highest first, so that the newest patron comes first.</summary>
    NewestFirst = 1,

    /// <summary>By last name, then first name, then Koha number (brief 006, part 3, rule 4).</summary>
    ByName,
}
