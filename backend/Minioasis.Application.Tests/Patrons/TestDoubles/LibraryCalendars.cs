using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Tests.Loans.TestDoubles;

namespace Minioasis.Application.Tests.Patrons.TestDoubles;

/// <summary>Library calendars whose today the test sets.</summary>
internal static class LibraryCalendars
{
    public static readonly TimeZoneInfo KualaLumpur = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kuala_Lumpur");

    /// <summary>The day of the examples of brief 028, rule 1.</summary>
    public static readonly DateOnly Today = new(2026, 12, 12);

    /// <summary>A calendar in Kuala Lumpur at 10:00 on <paramref name="day"/>, or on <see cref="Today"/>.</summary>
    public static LibraryCalendar On(DateOnly? day = null) =>
        new(
            new FixedTimeProvider(new DateTimeOffset((day ?? Today).ToDateTime(new TimeOnly(10, 0)), TimeSpan.FromHours(8))),
            KualaLumpur);
}
