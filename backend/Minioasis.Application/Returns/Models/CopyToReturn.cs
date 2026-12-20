using Minioasis.Application.Items.Models;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Returns.Models;

/// <summary>
/// The copy that a barcode names, as the library system holds it before a return with "Damaged" ticked (brief 044,
/// part 3).
/// </summary>
/// <param name="TitleId">The number of the copy's title.</param>
/// <param name="ItemId">The number of the copy.</param>
/// <param name="OnLoan">Whether the copy is on loan.</param>
/// <param name="Damaged">Whether the library system holds the copy as damaged.</param>
public sealed record CopyToReturn(TitleId TitleId, ItemId ItemId, bool OnLoan, bool Damaged);
