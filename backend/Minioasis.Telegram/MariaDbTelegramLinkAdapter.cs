using Microsoft.Extensions.Logging;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.TelegramLinks.Abstractions;
using Minioasis.Application.TelegramLinks.Models;
using Minioasis.Application.TelegramLinks.Results;
using MySqlConnector;

namespace Minioasis.Telegram;

/// <summary>
/// Gives Application the Telegram links of <see cref="TelegramChatStore"/>, and turns a failure of MariaDB into
/// Application's "unavailable" (brief 062, part 3; ER-010). It logs the cause, because the answer to staff hides it.
/// </summary>
/// <param name="chats">The store, or <c>null</c> when the database is not configured.</param>
/// <param name="logger">Receives the cause of a failure.</param>
internal sealed class MariaDbTelegramLinkAdapter(
    TelegramChatStore? chats,
    ILogger<MariaDbTelegramLinkAdapter> logger) : ITelegramLinkGateway
{
    public Task<ListedPage<TelegramLink>?> ListAsync(TelegramLinkFilter? filter, ListPage page, CancellationToken cancellationToken) =>
        TryAsync<ListedPage<TelegramLink>>(async store => await store.ListPageAsync(filter, page, cancellationToken));

    public async Task<RemoveTelegramLinkGatewayResult> RemoveAsync(long chatId, CancellationToken cancellationToken) =>
        await TryAsync(async store => await store.RemoveAsync(chatId, cancellationToken) is { } patronNumber
            ? RemoveTelegramLinkGatewayResult.Removed(patronNumber)
            : RemoveTelegramLinkGatewayResult.NotFound)
        ?? RemoveTelegramLinkGatewayResult.Unavailable;

    /// <summary>The answer of <paramref name="call"/>, or <c>null</c> when MariaDB failed or is not configured.</summary>
    private async Task<T?> TryAsync<T>(Func<TelegramChatStore, Task<T>> call)
        where T : class
    {
        if (chats is null)
        {
            logger.LogError(
                "The database of the Telegram links is not configured: {AddressSetting} or {PasswordSetting} is not set.",
                TelegramServiceCollectionExtensions.DatabaseAddressSetting,
                TelegramServiceCollectionExtensions.DatabasePasswordSetting);
            return null;
        }

        try
        {
            return await call(chats);
        }
        catch (MySqlException exception)
        {
            logger.LogError(exception, "The database of the Telegram links failed.");
            return null;
        }
    }
}
