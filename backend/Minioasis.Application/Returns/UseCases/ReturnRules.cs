using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Returns.Models;
using Minioasis.Application.Returns.Responses;

namespace Minioasis.Application.Returns.UseCases;

/// <summary>
/// The rules that both return operations apply to a person (brief 008, part 3, rule 5) and to the lateness of a return
/// (brief 044, rule 1).
/// </summary>
internal static class ReturnRules
{
    /// <summary>
    /// The days by which a return is late (brief 044, rule 1). A return is late when it is after the due date-time;
    /// it is then late by the calendar days from the library's date of the due date-time to the library's date of the
    /// return, and by at least 1. Otherwise it is late by 0 days.
    /// </summary>
    public static int DaysLate(DateTimeOffset returnedAt, DateTimeOffset dueAt, LibraryCalendar calendar) =>
        returnedAt > dueAt
            ? Math.Max(1, calendar.DateOf(returnedAt).DayNumber - calendar.DateOf(dueAt).DayNumber)
            : 0;

    /// <summary>
    /// The person as the client sees them. The name is the first name, a space, and the last name; when Koha holds
    /// only one part, the name is that part. A part that is missing or holds only white space is not held.
    /// </summary>
    public static ReturnPersonResponse? ToResponse(ReturnPatron? patron) =>
        patron is null
            ? null
            : new ReturnPersonResponse(
                patron.Id.ToString(),
                patron.CardNumber,
                string.Join(' ', new[] { patron.FirstName, patron.LastName }.Where(part => !string.IsNullOrWhiteSpace(part))));
}
