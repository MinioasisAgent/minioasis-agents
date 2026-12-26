using Minioasis.Application.Fines.Models;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Tests.Patrons.TestDoubles;

/// <summary>Stores the marks that reach it in order, as text, and answers each with what the test sets.</summary>
internal sealed class FakePatronMarkGateway : IPatronMarkGateway
{
    private readonly List<string> writes = [];

    /// <summary>When set, each write that adds a mark throws this failure after it is stored as text.</summary>
    public KohaFailedException? AddFailure
    {
        get; set;
    }

    /// <summary>When set, each write that removes a deferral throws this failure after it is stored as text.</summary>
    public KohaFailedException? RemoveFailure
    {
        get; set;
    }

    /// <summary>
    /// Each write: <c>defer 153</c>, <c>undefer 7</c> (the attribute number), or <c>terminate 2027-02-01 DepositWithdrawn</c>,
    /// followed for the other reasons by the donated amount or the explanation in brackets, such as
    /// <c>terminate 2027-02-01 DepositDonated [30.5]</c> or <c>terminate 2027-02-01 RulesBroken [Damaged a book]</c>.
    /// </summary>
    public IReadOnlyList<string> Writes => writes;

    public Task AddDeferralAsync(PatronId patronId, ChargeId chargeId, CancellationToken cancellationToken)
    {
        writes.Add($"defer {chargeId}");
        return AddFailure is null ? Task.CompletedTask : Task.FromException(AddFailure);
    }

    public Task RemoveDeferralAsync(PatronId patronId, PatronDeferral deferral, CancellationToken cancellationToken)
    {
        writes.Add($"undefer {deferral.AttributeId}");
        return RemoveFailure is null ? Task.CompletedTask : Task.FromException(RemoveFailure);
    }

    public Task AddTerminationAsync(
        PatronId patronId,
        DateOnly on,
        TerminationReason reason,
        decimal? donated,
        string? explanation,
        CancellationToken cancellationToken)
    {
        writes.Add(FormattableString.Invariant($"terminate {on:yyyy-MM-dd} {reason}{(donated is null ? "" : $" [{donated}]")}{(explanation is null ? "" : $" [{explanation}]")}"));
        return AddFailure is null ? Task.CompletedTask : Task.FromException(AddFailure);
    }
}
