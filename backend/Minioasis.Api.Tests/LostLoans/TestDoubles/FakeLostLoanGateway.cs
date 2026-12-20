using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.LostLoans.Abstractions;
using Minioasis.Application.LostLoans.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Models;
using System.Collections.Concurrent;
using System.Globalization;

namespace Minioasis.Api.Tests.LostLoans.TestDoubles;

/// <summary>
/// The gateway of marking a loan lost, answering with what the test sets, recording each call in order, and throwing
/// <see cref="Failure"/> at the call named <see cref="FailingCall"/>.
/// </summary>
internal sealed class FakeLostLoanGateway : ILostLoanGateway
{
    private readonly ConcurrentQueue<string> calls = new();

    public IReadOnlyList<TitleHold> Holds { get; set; } = [];

    public IReadOnlyList<int> LostCharges { get; set; } = [];

    /// <summary>The first word of the call that throws, such as <c>return</c>.</summary>
    public string? FailingCall
    {
        get; set;
    }

    public KohaFailedException? Failure
    {
        get; set;
    }

    public IReadOnlyList<string> Calls => [.. calls];

    public Task<IReadOnlyList<TitleHold>> ListTitleHoldsAsync(TitleId titleId, CancellationToken cancellationToken) =>
        Answer($"holds {titleId}", Holds);

    public Task<IReadOnlyList<int>> ListLostChargesAsync(PatronId patronId, LoanId loanId, CancellationToken cancellationToken) =>
        Answer($"charges {patronId} {loanId}", LostCharges);

    public Task AddLostChargeAsync(PatronId patronId, LoanId loanId, ItemId itemId, decimal amount, CancellationToken cancellationToken) =>
        Answer($"charge {patronId} {loanId} {itemId} {amount.ToString(CultureInfo.InvariantCulture)}", true);

    public Task ReturnCopyAsync(ItemId itemId, CancellationToken cancellationToken) =>
        Answer($"return {itemId}", true);

    public Task MarkCopyLostAsync(TitleId titleId, ItemId itemId, CancellationToken cancellationToken) =>
        Answer($"lost {titleId} {itemId}", true);

    private Task<T> Answer<T>(string call, T result)
    {
        calls.Enqueue(call);
        return Failure is not null && call.Split(' ')[0] == FailingCall ? Task.FromException<T>(Failure) : Task.FromResult(result);
    }
}
