using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Tests.Patrons.TestDoubles;

/// <summary>
/// Answers each read with the next of the records, and every read after the last with the last one. A
/// <see langword="null"/> record means that Koha has no such patron.
/// </summary>
internal sealed class FakeGetPatronGateway(params GetPatronResponse?[] results) : IGetPatronGateway
{
    private readonly List<PatronId> patronIds = [];
    private int calls;

    public int Calls => calls;

    /// <summary>The patron of each read, in order.</summary>
    public IReadOnlyList<PatronId> PatronIds => patronIds;

    /// <summary>The reads, counted from 1, that throw the failure given.</summary>
    public Dictionary<int, KohaFailedException> FailingCalls { get; } = [];

    public PatronId? LastPatronId
    {
        get; private set;
    }

    public Task<GetPatronResponse?> GetPatronAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        var call = Interlocked.Increment(ref calls);
        LastPatronId = patronId;
        patronIds.Add(patronId);
        return FailingCalls.TryGetValue(call, out var failure)
            ? Task.FromException<GetPatronResponse?>(failure)
            : Task.FromResult(results[Math.Min(call, results.Length) - 1]);
    }
}
