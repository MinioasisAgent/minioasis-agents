using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Minioasis.Application.Notices.Abstractions;
using Minioasis.Application.Patrons.UseCases;
using System.Globalization;
using Telegram.Bot;

namespace Minioasis.Telegram;

public static class TelegramServiceCollectionExtensions
{
    public const string TokenSetting = "MINIOASIS_TELEGRAM_BOT_TOKEN";
    public const string ApiUrlSetting = "MINIOASIS_TELEGRAM_API_URL";
    public const string DatabasePathSetting = "MINIOASIS_TELEGRAM_DB_PATH";
    public const string ReminderDaysSetting = "MINIOASIS_TELEGRAM_REMINDER_DAYS";

    /// <summary>The reminder days when <see cref="ReminderDaysSetting"/> is not set (step 11).</summary>
    private const int DefaultReminderDays = 3;

    /// <summary>
    /// Registers the patrons' Telegram bot as a hosted service when <see cref="TokenSetting"/> is set, and nothing
    /// otherwise (brief 038, decision 1; AR-005). The bot then also replaces the notification port's default, so that
    /// staff actions reach the bot (part 3). The bot calls Telegram at <see cref="ApiUrlSetting"/>, or at Telegram's own
    /// server when that is not set. A setting that the bot cannot use stops the backend at startup.
    /// </summary>
    public static IServiceCollection AddTelegramBot(this IServiceCollection services, IConfiguration configuration)
    {
        var token = configuration[TokenSetting];
        if (string.IsNullOrWhiteSpace(token))
        {
            return services;
        }

        var databasePath = configuration[DatabasePathSetting];
        if (string.IsNullOrWhiteSpace(databasePath))
        {
            throw new InvalidOperationException($"{DatabasePathSetting} is required when {TokenSetting} is set.");
        }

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
            new TelegramChatStore(databasePath),
            notices,
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetRequiredService<LibraryCalendar>(),
            provider.GetRequiredService<TimeProvider>(),
            reminderDays,
            provider.GetRequiredService<ILogger<MinioasisBot>>()));
        return services;
    }
}
