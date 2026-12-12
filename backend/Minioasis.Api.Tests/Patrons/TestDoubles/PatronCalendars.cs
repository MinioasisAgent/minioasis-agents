using Minioasis.Application.Patrons.UseCases;

namespace Minioasis.Api.Tests.Patrons.TestDoubles;

/// <summary>Library calendars whose today the test fixes, in place of the one that the setting builds.</summary>
internal static class PatronCalendars
{
    /// <summary>A calendar in Kuala Lumpur at 10:00 on 12/12/2026, the day of the examples of brief 028, rule 1.</summary>
    public static LibraryCalendar December12
    {
        get;
    } = new(
        new FixedTimeProvider(new DateTimeOffset(2026, 12, 12, 10, 0, 0, TimeSpan.FromHours(8))),
        TimeZoneInfo.FindSystemTimeZoneById("Asia/Kuala_Lumpur"));

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now.ToUniversalTime();
    }
}
