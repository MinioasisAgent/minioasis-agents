using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Results;

namespace Minioasis.Application.Tests.Patrons.TestDoubles;

/// <summary>Answers each read with the next of the results, and every read after the last with the last one.</summary>
internal sealed class FakeGetPatronGateway(params GetPatronGatewayResult[] results) : IGetPatronGateway
{
    private int calls;

    public int Calls => calls;

    public PatronId? LastPatronId
    {
        get; private set;
    }

    public Task<GetPatronGatewayResult> GetPatronAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        var call = Interlocked.Increment(ref calls);
        LastPatronId = patronId;
        return Task.FromResult(results[Math.Min(call, results.Length) - 1]);
    }
}
