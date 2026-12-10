using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Tests.Patrons.TestDoubles;

internal sealed class FakeListPatronGroupsGateway(ListGatewayResult<GroupValue> result) : IListPatronGroupsGateway
{
    private int calls;

    public FakeListPatronGroupsGateway(params GroupValue[] groups)
        : this(ListGatewayResult<GroupValue>.Listed(groups))
    {
    }

    public int Calls => calls;

    public Task<ListGatewayResult<GroupValue>> ListPatronGroupsAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        return Task.FromResult(result);
    }
}
