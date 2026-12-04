using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Results;

namespace Minioasis.Application.Tests.Members.TestDoubles;

internal sealed class FakeGetMemberGateway(GetMemberGatewayResult result) : IGetMemberGateway
{
    private int calls;

    public int Calls => calls;

    public MemberId? LastMemberId
    {
        get; private set;
    }

    public Task<GetMemberGatewayResult> GetMemberAsync(MemberId memberId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastMemberId = memberId;
        return Task.FromResult(result);
    }
}
