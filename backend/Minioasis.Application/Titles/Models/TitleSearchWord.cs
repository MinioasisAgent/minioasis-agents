namespace Minioasis.Application.Titles.Models;

/// <summary>
/// One word of a title search (brief 010, part 3, rule 1; brief 041, rule 1). A title matches the word when its title,
/// its author, or the barcode of one of its copies contains <see cref="Text"/>, or its ISBN contains
/// <see cref="IsbnText"/>, without regard to letter case.
/// </summary>
/// <param name="Text">The word as staff typed it, which the title, the author, and the barcode are compared with.</param>
/// <param name="IsbnText">
/// The word without its hyphens (U+002D), because brief 013 stores an ISBN without them. It is empty when the word is
/// only hyphens, and every ISBN then contains it.
/// </param>
public sealed record TitleSearchWord(string Text, string IsbnText);
