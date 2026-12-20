namespace Minioasis.Application.Titles.Models;

/// <summary>
/// The text fields of the advanced title search that match by words in the title or its copy (brief 025, part 2, step
/// 6). The fields whose names start with <c>Copy</c> belong to a copy of the title. The fields that match the names of
/// list entries are <see cref="TitleListField"/>.
/// </summary>
public enum TitleTextField
{
    Title = 1,
    Author,
    Isbn,
    Issn,
    CopyBarcode,
    CopyShelfMark,
}
