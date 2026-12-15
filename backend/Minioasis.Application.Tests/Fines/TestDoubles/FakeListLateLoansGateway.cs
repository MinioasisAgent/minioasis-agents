using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Results;
using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Tests.Fines.TestDoubles;

/// <summary>The batched read of late loans (brief 036, part 3), answering with what the test sets and recording each call.</summary>
internal sealed class FakeListLateLoansGateway : IListLateLoansGateway
{
    private int calls;

    public FinesGatewayResult<IReadOnlyList<PatronLateLoan>> Answer
    {
        get; set;
    } = FinesGatewayResult<IReadOnlyList<PatronLateLoan>>.Read([]);

    public int Calls => calls;

    public IReadOnlyCollection<PatronId>? LastPatronIds
    {
        get; private set;
    }

    public DateTimeOffset? LastDueBefore
    {
        get; private set;
    }

    public Task<FinesGatewayResult<IReadOnlyList<PatronLateLoan>>> ListLateLoansAsync(
        IReadOnlyCollection<PatronId> patronIds,
        DateTimeOffset dueBefore,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastPatronIds = [.. patronIds];
        LastDueBefore = dueBefore;
        return Task.FromResult(Answer);
    }
}
