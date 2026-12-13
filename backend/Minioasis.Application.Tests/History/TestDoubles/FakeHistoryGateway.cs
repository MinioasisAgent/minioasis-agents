using Minioasis.Application.History.Abstractions;
using Minioasis.Application.History.Models;
using Minioasis.Application.History.Results;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Tests.History.TestDoubles;

/// <summary>
/// The history gateway, answering with what the test sets: the log, and the copies, titles, and patrons that it holds,
/// of which each read returns those asked for. It records each call.
/// </summary>
internal sealed class FakeHistoryGateway : IHistoryGateway
{
    public HistoryLogGatewayResult Log { get; set; } = HistoryLogGatewayResult.Listed(0, []);

    public List<HistoryCopy> Copies { get; } = [];

    public List<HistoryTitle> Titles { get; } = [];

    public List<HistoryPerson> Patrons { get; } = [];

    /// <summary>The read that fails with <see cref="Failure"/>: "copies", "titles", or "patrons".</summary>
    public string? FailingRead
    {
        get; set;
    }

    public ListOutcome Failure { get; set; } = ListOutcome.Unavailable;

    public List<string> Calls { get; } = [];

    public HistoryQuery? LastQuery
    {
        get; private set;
    }

    public ListPage? LastPage
    {
        get; private set;
    }

    public Dictionary<string, IReadOnlyCollection<int>> Asked { get; } = [];

    public static DateTimeOffset At(string text) => DateTimeOffset.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

    public Task<HistoryLogGatewayResult> ReadLogAsync(HistoryQuery query, ListPage page, CancellationToken cancellationToken)
    {
        Calls.Add("log");
        LastQuery = query;
        LastPage = page;
        return Task.FromResult(Log);
    }

    public Task<ListGatewayResult<HistoryCopy>> ReadCopiesAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken) =>
        Task.FromResult(Read("copies", numbers, Copies, copy => copy.Number));

    public Task<ListGatewayResult<HistoryTitle>> ReadTitlesAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken) =>
        Task.FromResult(Read("titles", numbers, Titles, title => title.Number));

    public Task<ListGatewayResult<HistoryPerson>> ReadPatronsAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken) =>
        Task.FromResult(Read("patrons", numbers, Patrons, patron => patron.Number));

    private ListGatewayResult<T> Read<T>(string name, IReadOnlyCollection<int> numbers, List<T> held, Func<T, int> numberOf)
    {
        Calls.Add(name);
        Asked[name] = [.. numbers];
        return FailingRead == name
            ? ListGatewayResult<T>.Failed(Failure)
            : ListGatewayResult<T>.Listed([.. held.Where(record => numbers.Contains(numberOf(record)))]);
    }
}
