using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Reservations.Models;

/// <summary>
/// A copy found by its barcode, with the number of its title (brief 023, part 3, rule 11).
/// </summary>
public sealed record CopyOfTitle(TitleId TitleId, TitleCopy Copy);
