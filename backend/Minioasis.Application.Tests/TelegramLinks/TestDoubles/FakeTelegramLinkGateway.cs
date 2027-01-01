using Minioasis.Application.Shared.Models;
using Minioasis.Application.TelegramLinks.Abstractions;
using Minioasis.Application.TelegramLinks.Models;
using Minioasis.Application.TelegramLinks.Results;

namespace Minioasis.Application.Tests.TelegramLinks.TestDoubles;

/// <summary>
/// The links' gateway, answering with what the test sets and recording each call. <see cref="Found"/> <c>null</c> means
/// that the database is unavailable.
/// </summary>
internal sealed class FakeTelegramLinkGateway : ITelegramLinkGateway
{
    public ListedPage<TelegramLink>? Found { get; set; } = new(0, []);

    public RemoveTelegramLinkGatewayResult Removal { get; set; } = RemoveTelegramLinkGatewayResult.NotFound;

    public List<(TelegramLinkFilter? Filter, int Page, int PageSize)> Listed { get; } = [];

    public List<long> Removed { get; } = [];

    public Task<ListedPage<TelegramLink>?> ListAsync(TelegramLinkFilter? filter, ListPage page, CancellationToken cancellationToken)
    {
        Listed.Add((filter, page.Number, page.Size));
        return Task.FromResult(Found);
    }

    public Task<RemoveTelegramLinkGatewayResult> RemoveAsync(long chatId, CancellationToken cancellationToken)
    {
        Removed.Add(chatId);
        return Task.FromResult(Removal);
    }
}
