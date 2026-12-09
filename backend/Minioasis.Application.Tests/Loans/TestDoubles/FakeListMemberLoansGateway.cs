using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Members.Models;

namespace Minioasis.Application.Tests.Loans.TestDoubles;

internal sealed class FakeListMemberLoansGateway(ListMemberLoansGatewayResult result) : IListMemberLoansGateway
{
    private int calls;

    public int Calls => calls;

    public MemberId? LastMemberId
    {
        get; private set;
    }

    public Task<ListMemberLoansGatewayResult> ListMemberLoansAsync(MemberId memberId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastMemberId = memberId;
        return Task.FromResult(result);
    }
}
