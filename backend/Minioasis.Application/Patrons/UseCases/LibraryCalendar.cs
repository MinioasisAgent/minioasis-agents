namespace Minioasis.Application.Patrons.UseCases;

/// <summary>
/// The library's calendar: today's date in the library's time zone, the setting <c>MINIOASIS_TIME_ZONE</c> (brief 028,
/// part 3, "The library's date"). Api builds it from the setting.
/// </summary>
public sealed class LibraryCalendar(TimeProvider timeProvider, TimeZoneInfo timeZone)
{
    /// <summary>The calendar date in the library's time zone at this moment.</summary>
    public DateOnly Today() => DateOf(timeProvider.GetUtcNow());

    /// <summary>The calendar date in the library's time zone at <paramref name="moment"/> (brief 044, rule 1).</summary>
    public DateOnly DateOf(DateTimeOffset moment) =>
        DateOnly.FromDateTime(InLibraryTime(moment).DateTime);

    /// <summary><paramref name="moment"/> with the offset of the library's time zone (brief 062, part 2, step 2).</summary>
    public DateTimeOffset InLibraryTime(DateTimeOffset moment) => TimeZoneInfo.ConvertTime(moment, timeZone);

    /// <summary>
    /// The first moment of <paramref name="date"/> in the library's time zone, at that zone's offset from UTC then
    /// (brief 034, rule 2).
    /// </summary>
    public DateTimeOffset StartOf(DateOnly date)
    {
        var midnight = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(midnight, timeZone.GetUtcOffset(midnight));
    }
}
