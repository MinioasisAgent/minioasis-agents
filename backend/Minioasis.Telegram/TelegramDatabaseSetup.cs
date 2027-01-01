using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Minioasis.Telegram;

/// <summary>
/// Creates the table of the Telegram links when the backend starts, whether or not the bot runs (brief 062, decision 3).
/// It does not hold up the backend's start. While MariaDB cannot be reached, it tries again every 5 seconds (rule 9).
/// </summary>
internal sealed class TelegramDatabaseSetup(
    TelegramChatStore chats,
    TimeProvider timeProvider,
    ILogger<TelegramDatabaseSetup> logger) : BackgroundService
{
    internal static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    private readonly TaskCompletionSource completed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Completes when MariaDB has answered and the table exists. The bot waits for it before it starts.</summary>
    public Task Completed => completed.Task;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        string? lastFailure = null;
        while (true)
        {
            try
            {
                await chats.CreateAsync(stoppingToken);
                logger.LogInformation("The database of the Telegram links is ready.");
                completed.SetResult();
                return;
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
            {
                // MariaDB can stay away for hours, so the same failure is logged once. A different one is logged again:
                // a wrong password shows up only after MariaDB can be reached.
                if (exception.Message != lastFailure)
                {
                    lastFailure = exception.Message;
                    logger.LogError(
                        exception,
                        "The database of the Telegram links is not available. The backend tries again every 5 seconds, and the Telegram bot starts when the database answers.");
                }
            }

            await Task.Delay(RetryDelay, timeProvider, stoppingToken);
        }
    }
}
