using Minioasis.Application.Items.Models;

namespace Minioasis.Application.Reservations.Models;

/// <summary>
/// One copy of a title, with the values that decide whether it can be lent and whether it is on the shelf (brief 023,
/// part 3, rules 3 and 10), and its barcode.
/// </summary>
/// <param name="LostStatus">The library system's <c>lost_status</c>; 0 when the copy is not lost.</param>
/// <param name="Withdrawn">The library system's <c>withdrawn</c>; 0 when the copy is not withdrawn.</param>
/// <param name="NotForLoanStatus">
/// The library system's <c>effective_not_for_loan_status</c>; 0 when neither the copy itself nor its item type is marked
/// "not for loan".
/// </param>
/// <param name="CheckedOut">Whether the copy has a <c>checked_out_date</c>.</param>
/// <param name="Barcode">The copy's barcode, or <c>null</c> when it has none.</param>
public sealed record TitleCopy(ItemId ItemId, int LostStatus, int Withdrawn, int NotForLoanStatus, bool CheckedOut, string? Barcode);
