using Minioasis.Application.History.Abstractions;
using Minioasis.Application.History.Models;
using Minioasis.Application.Shared.Models;

namespace Minioasis.Application.Tests.History.TestDoubles;

/// <summary>
/// The history gateway, answering with what the test sets: the log, and the copies, titles, and patrons that it holds,
/// of which each read returns those asked for, the patron with a card number, found among <see cref="Patrons"/>, and the
/// numbers of <see cref="FoundCopies"/> for a title or a barcode, at most as many as asked for. It records each call, and
/// throws <see cref="PatronFailure"/> from <see cref="FindPatronAsync"/> and <see cref="ReadPatronsAsync"/>, and
/// <see cref="CopyFailure"/> from <see cref="FindCopiesAsync"/>, when the test sets one.
/// </summary>
internal sealed class FakeHistoryGateway : IHistoryGateway
{
    public ListedPage<LoggedEvent> Log { get; set; } = new(0, []);

    public List<HistoryCopy> Copies { get; } = [];

    public List<HistoryTitle> Titles { get; } = [];

    public List<HistoryPerson> Patrons { get; } = [];

    public List<string> Calls { get; } = [];

    public Exception? PatronFailure
    {
        get; set;
    }

    /// <summary>The numbers of the copies that match any title and barcode.</summary>
    public List<int> FoundCopies { get; } = [];

    public Exception? CopyFailure
    {
        get; set;
    }

    /// <summary>The words, the barcode, and the limit of the last call to <see cref="FindCopiesAsync"/>.</summary>
    public (IReadOnlyList<string> Words, string? Barcode, int Limit)? AskedCopies
    {
        get; private set;
    }

    /// <summary>The card number of the last call to <see cref="FindPatronAsync"/>.</summary>
    public string? AskedCardNumber
    {
        get; private set;
    }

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

    public Task<ListedPage<LoggedEvent>> ReadLogAsync(HistoryQuery query, ListPage page, CancellationToken cancellationToken)
    {
        Calls.Add("log");
        LastQuery = query;
        LastPage = page;
        return Task.FromResult(Log);
    }

    public Task<IReadOnlyList<HistoryCopy>> ReadCopiesAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken) =>
        Task.FromResult(Read("copies", numbers, Copies, copy => copy.Number));

    public Task<IReadOnlyList<HistoryTitle>> ReadTitlesAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken) =>
        Task.FromResult(Read("titles", numbers, Titles, title => title.Number));

    public Task<IReadOnlyList<HistoryPerson>> ReadPatronsAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken) =>
        PatronFailure is not null
            ? Task.FromException<IReadOnlyList<HistoryPerson>>(PatronFailure)
            : Task.FromResult(Read("patrons", numbers, Patrons, patron => patron.Number));

    public Task<int?> FindPatronAsync(string cardNumber, CancellationToken cancellationToken)
    {
        Calls.Add("patron by card number");
        AskedCardNumber = cardNumber;
        return PatronFailure is not null
            ? Task.FromException<int?>(PatronFailure)
            : Task.FromResult(Patrons.FirstOrDefault(patron => patron.CardNumber == cardNumber)?.Number);
    }

    public Task<IReadOnlyList<int>> FindCopiesAsync(
        IReadOnlyList<string> titleWords,
        string? barcode,
        int limit,
        CancellationToken cancellationToken)
    {
        Calls.Add("copies by title and barcode");
        AskedCopies = ([.. titleWords], barcode, limit);
        return CopyFailure is not null
            ? Task.FromException<IReadOnlyList<int>>(CopyFailure)
            : Task.FromResult<IReadOnlyList<int>>([.. FoundCopies.Take(limit)]);
    }

    private IReadOnlyList<T> Read<T>(string name, IReadOnlyCollection<int> numbers, List<T> held, Func<T, int> numberOf)
    {
        Calls.Add(name);
        Asked[name] = [.. numbers];
        return [.. held.Where(record => numbers.Contains(numberOf(record)))];
    }
}
