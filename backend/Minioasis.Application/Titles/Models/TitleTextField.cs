namespace Minioasis.Application.Titles.Models;

/// <summary>
/// The text fields of the advanced title search that match by words (brief 025, part 2, step 6). The fields whose
/// names start with <c>Copy</c> belong to a copy of the title.
/// </summary>
public enum TitleTextField
{
    Title = 1,
    Author,
    Isbn,
    Publisher,
    CopyBarcode,
    CopyShelfMark,
    CopySource,
}
