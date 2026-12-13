namespace Minioasis.Application.Patrons.UseCases;

/// <summary>
/// The library's calendar: today's date in the library's time zone, the setting <c>MINIOASIS_TIME_ZONE</c> (brief 028,
/// part 3, "The library's date"). Api builds it from the setting.
/// </summary>
public sealed class LibraryCalendar(TimeProvider timeProvider, TimeZoneInfo timeZone)
{
    /// <summary>The calendar date in the library's time zone at this moment.</summary>
    public DateOnly Today() =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), timeZone).DateTime);
}
