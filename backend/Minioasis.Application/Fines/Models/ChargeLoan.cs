namespace Minioasis.Application.Fines.Models;

/// <summary>
/// The dates of the loan that a charge comes from (brief 022, step 8, and rule 9), the schema <c>ChargeLoan</c> of
/// <c>contracts/minioasis.openapi.json</c>. Each date-time keeps the library system's offset from UTC.
/// </summary>
/// <param name="CheckoutDate">When the library system recorded the checkout.</param>
/// <param name="DueDate">The loan's due date and time.</param>
/// <param name="CheckinDate">
/// When the library system recorded the check-in, or <c>null</c> while the book is on loan and when the loan ended without
/// a return.
/// </param>
public sealed record ChargeLoan(DateTimeOffset CheckoutDate, DateTimeOffset DueDate, DateTimeOffset? CheckinDate);
