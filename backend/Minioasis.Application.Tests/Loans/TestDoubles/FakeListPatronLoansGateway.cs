using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Tests.Loans.TestDoubles;

internal sealed class FakeListPatronLoansGateway(ListPatronLoansGatewayResult result) : IListPatronLoansGateway
{
    private int calls;

    public int Calls => calls;

    public PatronId? LastPatronId
    {
        get; private set;
    }

    public Task<ListPatronLoansGatewayResult> ListPatronLoansAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPatronId = patronId;
        return Task.FromResult(result);
    }
}
