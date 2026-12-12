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
    /// <summary>Registers the setting and its startup check, and the calendar (AR-005).</summary>
    public static IServiceCollection AddLibraryCalendar(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<LibraryTimeZoneOptions>()
            .Configure(options => options.TimeZone = configuration[LibraryTimeZoneOptions.TimeZoneSetting])
            .ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<LibraryTimeZoneOptions>, LibraryTimeZoneOptionsValidator>());

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(provider =>
        {
            LibraryTimeZoneOptionsValidator.TryFind(
                provider.GetRequiredService<IOptions<LibraryTimeZoneOptions>>().Value.TimeZone!,
                out var timeZone);
            return new LibraryCalendar(provider.GetRequiredService<TimeProvider>(), timeZone);
        });
        return services;
    }
}
