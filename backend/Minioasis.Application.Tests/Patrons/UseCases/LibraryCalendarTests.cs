using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Tests.Loans.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Patrons.UseCases;

/// <summary>Brief 028, part 3, "The library's date": today is the calendar date in the library's time zone.</summary>
public sealed class LibraryCalendarTests
{
    [Theory]
    [InlineData("2026-12-11T15:59:59Z", "2026-12-11")]
    [InlineData("2026-12-11T16:00:00Z", "2026-12-12")]
    [InlineData("2026-12-12T15:59:59Z", "2026-12-12")]
    public void Today_is_the_date_in_the_librarys_time_zone_and_not_in_utc(string utc, string today)
    {
        var calendar = new LibraryCalendar(
            new FixedTimeProvider(DateTimeOffset.Parse(utc, System.Globalization.CultureInfo.InvariantCulture)),
            LibraryCalendars.KualaLumpur);

        Assert.Equal(DateOnly.Parse(today, System.Globalization.CultureInfo.InvariantCulture), calendar.Today());
    }
}
