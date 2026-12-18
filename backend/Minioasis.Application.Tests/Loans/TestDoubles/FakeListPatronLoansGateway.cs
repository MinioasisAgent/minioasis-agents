using Minioasis.Application.Loans.Abstractions;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Tests.Loans.TestDoubles;

internal sealed class FakeListPatronLoansGateway(IReadOnlyList<CurrentLoan>? result) : IListPatronLoansGateway
{
    private int calls;

    public int Calls => calls;

    /// <summary>When set, the read throws this failure.</summary>
    public KohaFailedException? Failure
    {
        get; init;
    }

    public PatronId? LastPatronId
    {
        get; private set;
    }

    public Task<IReadOnlyList<CurrentLoan>?> ListPatronLoansAsync(PatronId patronId, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPatronId = patronId;
        return Failure is null ? Task.FromResult(result) : Task.FromException<IReadOnlyList<CurrentLoan>?>(Failure);
    }
}
