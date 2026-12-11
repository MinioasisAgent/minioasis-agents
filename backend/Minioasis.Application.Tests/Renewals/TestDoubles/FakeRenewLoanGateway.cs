using Minioasis.Application.Loans.Models;
using Minioasis.Application.Renewals.Abstractions;
using Minioasis.Application.Renewals.Results;

namespace Minioasis.Application.Tests.Renewals.TestDoubles;

internal sealed class FakeRenewLoanGateway(RenewLoanGatewayResult result) : IRenewLoanGateway
{
    private int calls;

    public int Calls => calls;

    public LoanId? LastLoanId
    {
        get; private set;
    }

    public Task<RenewLoanGatewayResult> RenewLoanAsync(LoanId loanId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastLoanId = loanId;
        return Task.FromResult(result);
    }
}
