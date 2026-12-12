using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Results;

namespace Minioasis.Application.Tests.Loans.TestDoubles;

internal sealed class FakeGetRenewalsAllowedGateway(GetRenewalsAllowedGatewayResult result) : IGetRenewalsAllowedGateway
{
    private int calls;

    public int Calls => calls;

    public string? LastPatronTypeCode
    {
        get; private set;
    }

    public Task<GetRenewalsAllowedGatewayResult> GetRenewalsAllowedAsync(string patronTypeCode, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPatronTypeCode = patronTypeCode;
        return Task.FromResult(result);
    }
}
