using Minioasis.Application.Loans.Abstractions;

namespace Minioasis.Application.Tests.Loans.TestDoubles;

internal sealed class FakeGetRenewalsAllowedGateway(int? result) : IGetRenewalsAllowedGateway
{
    private int calls;

    public int Calls => calls;

    public string? LastPatronTypeCode
    {
        get; private set;
    }

    public Task<int?> GetRenewalsAllowedAsync(string patronTypeCode, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPatronTypeCode = patronTypeCode;
        return Task.FromResult(result);
    }
}
