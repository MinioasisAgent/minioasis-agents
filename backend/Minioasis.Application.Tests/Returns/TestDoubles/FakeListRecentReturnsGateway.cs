using Minioasis.Application.Returns.Abstractions;
using Minioasis.Application.Returns.Results;
using Minioasis.Application.Shared.Models;

namespace Minioasis.Application.Tests.Returns.TestDoubles;

internal sealed class FakeListRecentReturnsGateway(ListRecentReturnsGatewayResult result) : IListRecentReturnsGateway
{
    private int calls;

    public int Calls => calls;

    public ListPage? LastPage
    {
        get; private set;
    }

    public Task<ListRecentReturnsGatewayResult> ListRecentReturnsAsync(ListPage page, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPage = page;
        return Task.FromResult(result);
    }
}
