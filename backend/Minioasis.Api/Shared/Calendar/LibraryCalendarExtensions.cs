using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Minioasis.Application.Patrons.UseCases;

namespace Minioasis.Api.Shared.Calendar;

/// <summary>
/// The library's calendar (brief 028, part 3, "The library's date"): the setting <c>MINIOASIS_TIME_ZONE</c>, its
/// startup check, and the <see cref="LibraryCalendar"/> that the use cases read today's date from.
/// </summary>
internal static class LibraryCalendarExtensions
{
    /// <summary>
    /// Registers the setting and its startup check, and the calendar (AR-005). The check refuses a time zone that is
    /// missing, blank, or not an IANA time zone name that the machine knows. A Windows time zone name, such as
    /// <c>Singapore Standard Time</c>, is refused too. The message names the setting.
    /// </summary>
    public static IServiceCollection AddLibraryCalendar(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<LibraryTimeZoneOptions>()
            .Configure(options => options.TimeZone = configuration[LibraryTimeZoneOptions.TimeZoneSetting])
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.TimeZone),
                $"{LibraryTimeZoneOptions.TimeZoneSetting} is missing or blank.")
            .Validate(
                options => string.IsNullOrWhiteSpace(options.TimeZone) || TryFind(options.TimeZone, out _),
                $"{LibraryTimeZoneOptions.TimeZoneSetting} must be an IANA time zone name, such as Asia/Kuala_Lumpur.")
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(provider =>
        {
            TryFind(provider.GetRequiredService<IOptions<LibraryTimeZoneOptions>>().Value.TimeZone!, out var timeZone);
            return new LibraryCalendar(provider.GetRequiredService<TimeProvider>(), timeZone);
        });
        return services;
    }

    /// <summary>The time zone that an IANA name names, or false.</summary>
    private static bool TryFind(string name, out TimeZoneInfo timeZone) =>
        TimeZoneInfo.TryFindSystemTimeZoneById(name, out timeZone!) && timeZone.HasIanaId;
}
