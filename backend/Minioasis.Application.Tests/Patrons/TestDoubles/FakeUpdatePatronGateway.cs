using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Results;

namespace Minioasis.Application.Tests.Patrons.TestDoubles;

internal sealed class FakeUpdatePatronGateway(StoredPatronGatewayResult read, UpdatePatronOutcome write) : IUpdatePatronGateway
{
    private readonly List<string> calls = [];

    /// <summary>The calls in the order they were made: "read" and "update".</summary>
    public IReadOnlyList<string> Calls => calls;

    public PatronId? ReadPatronId
    {
        get; private set;
    }

    public PatronId? UpdatedPatronId
    {
        get; private set;
    }

    public PatronDetails? UpdatedDetails
    {
        get; private set;
    }

    public StoredPatron? UpdatedStored
    {
        get; private set;
    }

    public Task<StoredPatronGatewayResult> ReadPatronAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        calls.Add("read");
        ReadPatronId = patronId;
        return Task.FromResult(read);
    }

    public Task<UpdatePatronOutcome> UpdatePatronAsync(
        PatronId patronId,
        PatronDetails details,
        StoredPatron stored,
        CancellationToken cancellationToken)
    {
        calls.Add("update");
        UpdatedPatronId = patronId;
        UpdatedDetails = details;
        UpdatedStored = stored;
        return Task.FromResult(write);
    }
}
