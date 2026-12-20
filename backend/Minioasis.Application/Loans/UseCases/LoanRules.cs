using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Responses;
using System.Globalization;

namespace Minioasis.Application.Loans.UseCases;

/// <summary>
/// The rules that every loan operation applies to a loan (brief 007, part 3, rules 7 to 9; brief 021, rules 8 and 9).
/// </summary>
internal static class LoanRules
{
    /// <summary>
    /// The loan as the client sees it. The checkout date-time keeps the library system's offset (brief 034, step 6), and
    /// the due date is the calendar date of the due date-time (rule 7). The loan is overdue
    /// when its due date-time is earlier than <paramref name="now"/> (rule 8). The renewals are the library system's
    /// count (brief 021, rule 9). <paramref name="lost"/> is whether the copy counts as lost (brief 037, rule 4). The
    /// lost charge is <paramref name="lostCharge"/>'s charge for the copy's price (brief 039, part 3).
    /// </summary>
    public static LoanResponse ToResponse(CurrentLoan loan, DateTimeOffset now, bool lost, LostBookCharge lostCharge)
    {
        return new LoanResponse(
            loan.ItemId.ToString(),
            loan.BibliographicRecordId?.ToString(CultureInfo.InvariantCulture),
            loan.Barcode,
            loan.Title,
            loan.CheckedOutAt,
            // Rule 7: the calendar date at the due date-time's own offset from UTC, which is Koha's time zone,
            // without conversion.
            DateOnly.FromDateTime(loan.DueAt.DateTime),
            IsOverdue(loan, now),
            loan.Renewals,
            lost,
            lostCharge.For(loan.Price));
    }

    /// <summary>Whether the loan's due date-time is earlier than <paramref name="now"/> (brief 007, rule 8).</summary>
    public static bool IsOverdue(CurrentLoan loan, DateTimeOffset now)
    {
        return loan.DueAt < now;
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
}
