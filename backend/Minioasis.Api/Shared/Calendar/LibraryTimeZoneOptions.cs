namespace Minioasis.Api.Shared.Calendar;

/// <summary>
/// The library's time zone, read from the setting <c>MINIOASIS_TIME_ZONE</c> (brief 028, part 3, "The library's
/// date").
/// </summary>
internal sealed class LibraryTimeZoneOptions
{
    public const string TimeZoneSetting = "MINIOASIS_TIME_ZONE";

    /// <summary>An IANA time zone name, such as <c>Asia/Kuala_Lumpur</c>.</summary>
    public string? TimeZone
    {
        get; set;
    }
}
