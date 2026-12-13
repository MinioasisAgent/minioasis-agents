namespace Minioasis.Application.Titles.Models;

/// <summary>
/// One copy of a title as the library system holds it.
/// </summary>
/// <param name="Id">The copy's number in the library system, always positive.</param>
/// <param name="Barcode">The barcode, or null when the copy has none.</param>
/// <param name="ShelfMark">The shelf mark, or null.</param>
/// <param name="Source">Where the library got the copy, or null (brief 026, decision 3).</param>
/// <param name="Price">The price of the copy, above 0, or null when the library system holds none or 0 (brief 031, rule 1).</param>
public sealed record StoredCopy(int Id, string? Barcode, string? ShelfMark, string? Source, decimal? Price);
