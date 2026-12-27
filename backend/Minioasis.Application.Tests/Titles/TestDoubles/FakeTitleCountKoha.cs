using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Tests.Titles.TestDoubles;

/// <summary>
/// The library system as the count of titles sees it (brief 010, part 3, rule 6): it holds <see cref="Total"/> matching
/// titles, so a position holds a title exactly when it is at most <see cref="Total"/>. It records every position asked
/// for and the most reads that were waiting at the same time.
/// </summary>
internal sealed class FakeTitleCountKoha : ICountTitlesGateway
{
    private readonly Lock gate = new();
    private readonly List<int> positions = [];
    private int waiting;

    public int Total
    {
        get; set;
    }

    /// <summary>The position whose read throws <see cref="Failure"/>, or <c>null</c>.</summary>
    public int? FailingPosition
    {
        get; set;
    }

    public Exception? Failure
    {
        get; set;
    }

    /// <summary>The text search of every read, in no particular order within a round.</summary>
    public List<TitleSearch> Searches { get; } = [];

    /// <summary>The advanced search of every read.</summary>
    public List<TitleAdvancedSearch> AdvancedSearches { get; } = [];

    public IReadOnlyList<int> Positions
    {
        get
        {
            lock (gate)
            {
                return [.. positions];
            }
        }
    }

    public int MostReadsAtOnce
    {
        get;
        private set;
    }

    public Task<bool> HasTitleAtAsync(TitleSearch search, int position, CancellationToken cancellationToken)
    {
        lock (gate)
        {
            Searches.Add(search);
        }

        return ReadAsync(position);
    }

    public Task<bool> HasTitleAtAsync(TitleAdvancedSearch search, int position, CancellationToken cancellationToken)
    {
        lock (gate)
        {
            AdvancedSearches.Add(search);
        }

        return ReadAsync(position);
    }

    /// <summary>
    /// Counts the read as waiting until it yields once, so that reads that the caller starts together are counted
    /// together.
    /// </summary>
    private async Task<bool> ReadAsync(int position)
    {
        lock (gate)
        {
            positions.Add(position);
            waiting++;
            MostReadsAtOnce = Math.Max(MostReadsAtOnce, waiting);
        }

        await Task.Yield();
        lock (gate)
        {
            waiting--;
        }

        return position == FailingPosition && Failure is { } failure ? throw failure : position <= Total;
    }
}
