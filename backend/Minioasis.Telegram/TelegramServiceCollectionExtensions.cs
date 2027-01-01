using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Minioasis.Application.Notices.Abstractions;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.TelegramLinks.Abstractions;
using System.Globalization;
using Telegram.Bot;

namespace Minioasis.Telegram;

public static class TelegramServiceCollectionExtensions
{
    public const string TokenSetting = "MINIOASIS_TELEGRAM_BOT_TOKEN";
    public const string ApiUrlSetting = "MINIOASIS_TELEGRAM_API_URL";
    public const string DatabaseAddressSetting = "MINIOASIS_TELEGRAM_DB_ADDRESS";
    public const string DatabasePasswordSetting = "MINIOASIS_TELEGRAM_DB_PASSWORD";
    public const string ReminderDaysSetting = "MINIOASIS_TELEGRAM_REMINDER_DAYS";

    /// <summary>The reminder days when <see cref="ReminderDaysSetting"/> is not set (step 11).</summary>
    private const int DefaultReminderDays = 3;

    /// <summary>
    /// Registers the Telegram links for the staff page, and the patrons' Telegram bot when <see cref="TokenSetting"/> is
    /// set (brief 038, decision 1; brief 062, part 3; AR-005). A setting that they cannot use stops the backend at
    /// startup, and so does a token without the two settings of the database (brief 062, decision 4). Without a token and
    /// one of those two, the backend starts, and the links are unavailable.
    /// </summary>
    public static IServiceCollection AddTelegram(this IServiceCollection services, IConfiguration configuration)
    {
        var token = configuration[TokenSetting];
        var address = configuration[DatabaseAddressSetting];
        var password = configuration[DatabasePasswordSetting];
        var hasDatabase = !string.IsNullOrWhiteSpace(address) && !string.IsNullOrWhiteSpace(password);
        if (hasDatabase)
        {
            services.AddSingleton(CreateStore(address!, password!));
            services.AddSingleton<TelegramDatabaseSetup>();
            services.AddHostedService(provider => provider.GetRequiredService<TelegramDatabaseSetup>());
        }

        services.AddSingleton<ITelegramLinkGateway>(provider => new MariaDbTelegramLinkAdapter(
            provider.GetService<TelegramChatStore>(),
            provider.GetRequiredService<ILogger<MariaDbTelegramLinkAdapter>>()));

        if (string.IsNullOrWhiteSpace(token))
        {
            return services;
        }

        return hasDatabase
            ? services.AddTelegramBot(configuration, token)
            : throw new InvalidOperationException(
                $"{DatabaseAddressSetting} and {DatabasePasswordSetting} are required when {TokenSetting} is set.");
    }

    /// <summary>
    /// Registers the bot as a hosted service. It also replaces the notification port's default, so that staff actions
    /// reach the bot (brief 038, part 3). The bot calls Telegram at <see cref="ApiUrlSetting"/>, or at Telegram's own
    /// server when that is not set.
    /// </summary>
    private static IServiceCollection AddTelegramBot(this IServiceCollection services, IConfiguration configuration, string token)
    {
        var reminderDays = DefaultReminderDays;
        if (!string.IsNullOrWhiteSpace(configuration[ReminderDaysSetting])
            && !int.TryParse(configuration[ReminderDaysSetting], NumberStyles.None, CultureInfo.InvariantCulture, out reminderDays))
        {
            throw new InvalidOperationException($"{ReminderDaysSetting} must be a whole number of days, 0 or more.");
        }

        var apiUrl = configuration[ApiUrlSetting];
        TelegramBotClientOptions options;
        try
        {
            options = new TelegramBotClientOptions(token, string.IsNullOrWhiteSpace(apiUrl) ? null : apiUrl);
        }
        catch (ArgumentException)
        {
            // The message names no value, so that the token stays out of the log (ER-008).
            throw new InvalidOperationException(
                $"{TokenSetting} must have the form <digits>:<text>, and {ApiUrlSetting}, when set, must be an absolute address such as http://127.0.0.1:8081.");
        }

        var notices = new TelegramNoticeQueue();
        services.Replace(ServiceDescriptor.Singleton<IPatronNoticeGateway>(notices));
        services.AddHostedService(provider => new MinioasisBot(
            new TelegramBotClient(options),
            provider.GetRequiredService<TelegramChatStore>(),
            provider.GetRequiredService<TelegramDatabaseSetup>(),
            notices,
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetRequiredService<LibraryCalendar>(),
            provider.GetRequiredService<TimeProvider>(),
            reminderDays,
            provider.GetRequiredService<ILogger<MinioasisBot>>()));
        return services;
    }

    /// <summary>The store of the database at <paramref name="address"/>, of the form <c>host:port</c>.</summary>
    private static TelegramChatStore CreateStore(string address, string password)
    {
        var separator = address.LastIndexOf(':');
        return separator > 0
            && ushort.TryParse(address[(separator + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var port)
            && port > 0
                ? new TelegramChatStore(address[..separator], port, password)
                : throw new InvalidOperationException(
                    $"{DatabaseAddressSetting} must have the form <host>:<port>, such as 127.0.0.1:5306.");
    }
}
