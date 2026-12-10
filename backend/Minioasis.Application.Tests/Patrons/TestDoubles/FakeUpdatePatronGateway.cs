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

    public NewPatron? UpdatedPatron
    {
        get; private set;
    }

    public string? UpdatedLibraryCode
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
        NewPatron patron,
        string libraryCode,
        CancellationToken cancellationToken)
    {
        calls.Add("update");
        UpdatedPatronId = patronId;
        UpdatedPatron = patron;
        UpdatedLibraryCode = libraryCode;
        return Task.FromResult(write);
    }
}
