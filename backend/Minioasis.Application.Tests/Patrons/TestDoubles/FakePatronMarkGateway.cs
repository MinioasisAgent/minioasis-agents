using Minioasis.Application.Fines.Models;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;

namespace Minioasis.Application.Tests.Patrons.TestDoubles;

/// <summary>Stores the marks that reach it in order, as text, and answers each with what the test sets.</summary>
internal sealed class FakePatronMarkGateway : IPatronMarkGateway
{
    private readonly List<string> writes = [];

    public PatronMarkOutcome AddOutcome { get; set; } = PatronMarkOutcome.Done;

    public PatronMarkOutcome RemoveOutcome { get; set; } = PatronMarkOutcome.Done;

    /// <summary>Each write: <c>defer 153</c>, <c>undefer 7</c> (the attribute number), or <c>terminate 2027-02-01 RulesBroken</c>.</summary>
    public IReadOnlyList<string> Writes => writes;

    public Task<PatronMarkOutcome> AddDeferralAsync(PatronId patronId, ChargeId chargeId, CancellationToken cancellationToken)
    {
        writes.Add($"defer {chargeId}");
        return Task.FromResult(AddOutcome);
    }

    public Task<PatronMarkOutcome> RemoveDeferralAsync(PatronId patronId, PatronDeferral deferral, CancellationToken cancellationToken)
    {
        writes.Add($"undefer {deferral.AttributeId}");
        return Task.FromResult(RemoveOutcome);
    }

    public Task<PatronMarkOutcome> AddTerminationAsync(PatronId patronId, DateOnly on, TerminationReason reason, CancellationToken cancellationToken)
    {
        writes.Add($"terminate {on:yyyy-MM-dd} {reason}");
        return Task.FromResult(AddOutcome);
    }
}
