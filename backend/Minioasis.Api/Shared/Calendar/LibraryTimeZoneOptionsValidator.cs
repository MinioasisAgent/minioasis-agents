using Microsoft.Extensions.Options;

namespace Minioasis.Api.Shared.Calendar;

/// <summary>
/// Refuses a time zone that is missing, blank, or not an IANA time zone name that the machine knows (brief 028, part
/// 3). A Windows time zone name, such as <c>Singapore Standard Time</c>, is refused too. The message names the setting.
/// </summary>
internal sealed class LibraryTimeZoneOptionsValidator : IValidateOptions<LibraryTimeZoneOptions>
{
    public ValidateOptionsResult Validate(string? name, LibraryTimeZoneOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (string.IsNullOrWhiteSpace(options.TimeZone))
        {
            return ValidateOptionsResult.Fail($"{LibraryTimeZoneOptions.TimeZoneSetting} is missing or blank.");
        }

        return TryFind(options.TimeZone, out _)
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"{LibraryTimeZoneOptions.TimeZoneSetting} must be an IANA time zone name, such as Asia/Kuala_Lumpur.");
    }

    /// <summary>The time zone that an IANA name names, or false.</summary>
    public static bool TryFind(string name, out TimeZoneInfo timeZone) =>
        TimeZoneInfo.TryFindSystemTimeZoneById(name, out timeZone!) && timeZone.HasIanaId;
}
