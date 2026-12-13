namespace Minioasis.Application.Titles.Models;

/// <summary>
/// The fields of the advanced title search that match the names of the entries of a list (brief 032, part 2, step 8).
/// A title matches when the place holds the number of an entry whose name contains every word. <see cref="CopySource"/>
/// belongs to a copy of the title.
/// </summary>
public enum TitleListField
{
    Publisher = 1,
    Series,
    Tag,
    CopySource,
}
