using Minioasis.Application.Shared.Models;
using Minioasis.Application.TelegramLinks.Models;
using Minioasis.Application.TelegramLinks.Outcomes;
using Minioasis.Application.TelegramLinks.Results;

namespace Minioasis.Application.TelegramLinks.Abstractions;

/// <summary>
/// The links between Telegram chats and patrons, in the database of the patrons' Telegram bot (brief 062, part 3).
/// Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
/// </summary>
public interface ITelegramLinkGateway
{
    /// <summary>
    /// Returns the links of <paramref name="page"/> among those that <paramref name="filter"/> finds, or among all links
    /// when it is <c>null</c>, with the number of all of them: the newest registration first, and then by chat ID (rule
    /// 4). Returns <c>null</c> when the database fails, times out, or is not configured.
    /// </summary>
    Task<ListedPage<TelegramLink>?> ListAsync(TelegramLinkFilter? filter, ListPage page, CancellationToken cancellationToken);

    /// <summary>
    /// Deletes the link of the chat, and no other link (rule 6). <see cref="RemoveTelegramLinkOutcome.Unavailable"/>
    /// means that the database failed, timed out, or is not configured.
    /// </summary>
    Task<RemoveTelegramLinkGatewayResult> RemoveAsync(long chatId, CancellationToken cancellationToken);
}
