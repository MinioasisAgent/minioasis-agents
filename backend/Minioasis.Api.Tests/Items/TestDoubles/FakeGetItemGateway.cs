using Minioasis.Application.Items.Abstractions;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Items.Responses;

namespace Minioasis.Api.Tests.Items.TestDoubles;

internal sealed class FakeGetItemGateway(Func<ItemId, CancellationToken, Task<GetItemResponse?>> answer)
    : IGetItemGateway
{
    public FakeGetItemGateway(GetItemResponse? item)
        : this((_, _) => Task.FromResult(item))
    {
    }

    public int Calls => calls;

    public ItemId? LastItemId
    {
        get; private set;
    }

    private int calls;

    public Task<GetItemResponse?> GetItemAsync(ItemId itemId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastItemId = itemId;
        return answer(itemId, cancellationToken);
    }
}
