using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.LostLoans.Abstractions;
using Minioasis.Application.LostLoans.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Models;
using System.Globalization;

namespace Minioasis.Application.Tests.LostLoans.TestDoubles;

/// <summary>
/// Answers the reads with the holds and charges given, records every call in order with its values, and throws the
/// failure given for one named call.
/// </summary>
internal sealed class FakeLostLoanGateway : ILostLoanGateway
{
    public const string Holds = "holds";
    public const string Charges = "charges";
    public const string AddCharge = "A";
    public const string Return = "B";
    public const string MarkLost = "C";

    public IReadOnlyList<TitleHold> TitleHolds { get; init; } = [];

    public IReadOnlyList<int> LostCharges { get; init; } = [];

    /// <summary>The call that throws <see cref="Failure"/>, by its name, such as <see cref="Return"/>.</summary>
    public string? FailingCall
    {
        get; init;
    }

    public KohaFailedException Failure { get; init; } = new(KohaErrorDefinitions.Unavailable, "Koha could not be reached.");

    /// <summary>Every call, in order, with the values it received.</summary>
    public List<(string Name, string Values)> Calls { get; } = [];

    public IEnumerable<string> CallNames => Calls.Select(call => call.Name);

    public Task<IReadOnlyList<TitleHold>> ListTitleHoldsAsync(TitleId titleId, CancellationToken cancellationToken) =>
        Answer(Holds, $"title {titleId}", TitleHolds);

    public Task<IReadOnlyList<int>> ListLostChargesAsync(PatronId patronId, LoanId loanId, CancellationToken cancellationToken) =>
        Answer(Charges, $"patron {patronId}, loan {loanId}", LostCharges);

    public Task AddLostChargeAsync(PatronId patronId, LoanId loanId, ItemId itemId, decimal amount, CancellationToken cancellationToken) =>
        Answer(AddCharge, $"patron {patronId}, loan {loanId}, item {itemId}, amount {amount.ToString(CultureInfo.InvariantCulture)}", true);

    public Task ReturnCopyAsync(ItemId itemId, CancellationToken cancellationToken) =>
        Answer(Return, $"item {itemId}", true);

    public Task MarkCopyLostAsync(TitleId titleId, ItemId itemId, CancellationToken cancellationToken) =>
        Answer(MarkLost, $"title {titleId}, item {itemId}", true);

    private Task<T> Answer<T>(string name, string values, T result)
    {
        Calls.Add((name, values));
        return name == FailingCall ? Task.FromException<T>(Failure) : Task.FromResult(result);
    }
}
