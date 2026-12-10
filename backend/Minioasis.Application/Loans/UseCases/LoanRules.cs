using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Responses;
using System.Globalization;

namespace Minioasis.Application.Loans.UseCases;

/// <summary>
/// The rules that both loan operations apply to a loan (brief 007, part 3, rules 7 to 9).
/// </summary>
internal static class LoanRules
{
    /// <summary>
    /// The loan as the client sees it. The dates are the calendar dates of the date-times (rule 7). The loan is overdue
    /// when its due date-time is earlier than <paramref name="now"/> (rule 8).
    /// </summary>
    public static LoanResponse ToResponse(CurrentLoan loan, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(loan);

        return new LoanResponse(
            loan.ItemId.ToString(),
            loan.BibliographicRecordId?.ToString(CultureInfo.InvariantCulture),
            loan.Barcode,
            loan.Title,
            CalendarDate(loan.CheckedOutAt),
            CalendarDate(loan.DueAt),
            loan.DueAt < now);
    }

    /// <summary>
    /// Orders by the exact checkout date-time, the latest first, so that the book checked out last is at the top, also among
    /// books checked out on the same day; loans with the same checkout date-time are ordered by item number (rule 9). The due
    /// date does not count.
    /// </summary>
    public static IEnumerable<CurrentLoan> Ordered(IEnumerable<CurrentLoan> loans) =>
        loans
            .OrderByDescending(loan => loan.CheckedOutAt)
            .ThenBy(loan => loan.ItemId.Value);

    /// <summary>
    /// The calendar date of a date-time at its own offset from UTC, which is Koha's time zone, without conversion
    /// (rule 7).
    /// </summary>
    private static DateOnly CalendarDate(DateTimeOffset dateTime) => DateOnly.FromDateTime(dateTime.DateTime);
}
