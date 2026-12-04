using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Results;

namespace Minioasis.Application.Tests.Members.TestDoubles;

internal sealed class FakeListMemberGroupsGateway(ListGatewayResult<GroupValue> result) : IListMemberGroupsGateway
{
    private int calls;

    public FakeListMemberGroupsGateway(params GroupValue[] groups)
        : this(ListGatewayResult<GroupValue>.Listed(groups))
    {
    }

    public int Calls => calls;

    public Task<ListGatewayResult<GroupValue>> ListMemberGroupsAsync(CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        return Task.FromResult(result);
    }
}
