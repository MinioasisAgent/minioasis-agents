using Minioasis.Application.History.Abstractions;
using Minioasis.Application.History.Models;
using Minioasis.Application.Shared.Models;

namespace Minioasis.Api.Tests.History.TestDoubles;

/// <summary>
/// The history gateway, answering with what the test sets and recording each call.
/// </summary>
internal sealed class FakeHistoryGateway : IHistoryGateway
{
    private int calls;

    public ListedPage<LoggedEvent> Log { get; set; } = new(0, []);

    public IReadOnlyList<HistoryCopy> Copies { get; set; } = [];

    public IReadOnlyList<HistoryTitle> Titles { get; set; } = [];

    public IReadOnlyList<HistoryPerson> Patrons { get; set; } = [];

    /// <summary>The number of calls to the gateway, which is 0 when Koha was not called.</summary>
    public int Calls => calls;

    public HistoryQuery? LastQuery
    {
        get; private set;
    }

    public ListPage? LastPage
    {
        get; private set;
    }

    public Task<ListedPage<LoggedEvent>> ReadLogAsync(HistoryQuery query, ListPage page, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        LastQuery = query;
        LastPage = page;
        return Task.FromResult(Log);
    }

    public Task<IReadOnlyList<HistoryCopy>> ReadCopiesAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        return Task.FromResult(Copies);
    }

    public Task<IReadOnlyList<HistoryTitle>> ReadTitlesAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        return Task.FromResult(Titles);
    }

    public Task<IReadOnlyList<HistoryPerson>> ReadPatronsAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        return Task.FromResult(Patrons);
    }

    /// <summary>The patron among <see cref="Patrons"/> with the card number, or <c>null</c>.</summary>
    public Task<int?> FindPatronAsync(string cardNumber, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        return Task.FromResult(Patrons.FirstOrDefault(patron => patron.CardNumber == cardNumber)?.Number);
    }
}
