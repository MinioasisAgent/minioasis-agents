using Minioasis.Application.Reservations.Models;

namespace Minioasis.Application.Titles.Models;

/// <summary>
/// One copy of a title of the titles list (brief 010, part 3, rules 5 and 7; brief 027, rule 3).
/// </summary>
/// <param name="Copy">The values that decide whether the copy is on the shelf (brief 010, part 3, rule 7).</param>
/// <param name="Checkouts">How often and how recently the copy was checked out.</param>
public sealed record FoundCopy(TitleCopy Copy, CheckoutSummary Checkouts);
