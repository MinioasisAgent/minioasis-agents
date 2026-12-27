using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using System.Collections.Concurrent;

namespace Minioasis.Application.Tests.Titles.TestDoubles;

/// <summary>
/// The library system as the count of titles sees it (brief 010, part 3, rule 6): it holds <see cref="Total"/> matching
/// titles, so a position holds a title exactly when it is at most <see cref="Total"/>.
/// </summary>
/// <remarks>
/// <see cref="RunAsync{TResult}"/> runs the count on one thread and answers no read while the count can still run. So
/// the reads that wait for an answer together are exactly the reads that the count sent at the same time, and each
/// such group is recorded as one round. A broken count fails within <see cref="Limit"/> or <see cref="MostRounds"/>
/// rounds instead of hanging the test run (TS-007).
/// </remarks>
internal sealed class FakeTitleCountKoha : ICountTitlesGateway
{
    /// <summary>More rounds than a correct count of any total needs.</summary>
    public const int MostRounds = 40;

    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    private readonly List<(int Position, TaskCompletionSource<bool> Answer)> waiting = [];
    private readonly List<int[]> rounds = [];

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

    /// <summary>The text search of every read.</summary>
    public List<TitleSearch> Searches { get; } = [];

    /// <summary>The advanced search of every read.</summary>
    public List<TitleAdvancedSearch> AdvancedSearches { get; } = [];

    /// <summary>The positions of each round, in the order the count asked for them.</summary>
    public IReadOnlyList<int[]> Rounds => rounds;

    public IReadOnlyList<int> Positions => [.. rounds.SelectMany(round => round)];

    public Task<bool> HasTitleAtAsync(TitleSearch search, int position, CancellationToken cancellationToken)
    {
        Searches.Add(search);
        return Wait(position);
    }

    public Task<bool> HasTitleAtAsync(TitleAdvancedSearch search, int position, CancellationToken cancellationToken)
    {
        AdvancedSearches.Add(search);
        return Wait(position);
    }

    /// <summary>
    /// Runs <paramref name="count"/>, answers its reads round by round, and returns its result, or fails after
    /// <see cref="Limit"/>.
    /// </summary>
    public Task<TResult> RunAsync<TResult>(Func<Task<TResult>> count, CancellationToken cancellationToken) =>
        Task.Run(() => Drive(count), cancellationToken).WaitAsync(Limit, cancellationToken);

    private Task<bool> Wait(int position)
    {
        var answer = new TaskCompletionSource<bool>();
        waiting.Add((position, answer));
        return answer.Task;
    }

    private TResult Drive<TResult>(Func<Task<TResult>> count)
    {
        using var context = new OneThreadContext();
        SynchronizationContext.SetSynchronizationContext(context);
        try
        {
            var task = count();
            while (true)
            {
                context.RunQueued();
                if (task.IsCompleted)
                {
                    return task.GetAwaiter().GetResult();
                }

                if (waiting.Count == 0)
                {
                    context.RunNext(Limit);
                    continue;
                }

                if (rounds.Count == MostRounds)
                {
                    throw new InvalidOperationException($"The count did not end after {MostRounds} rounds.");
                }

                var round = waiting.ToArray();
                waiting.Clear();
                rounds.Add([.. round.Select(read => read.Position)]);
                foreach (var (position, answer) in round)
                {
                    if (position == FailingPosition && Failure is { } failure)
                    {
                        answer.SetException(failure);
                    }
                    else
                    {
                        answer.SetResult(position <= Total);
                    }
                }
            }
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(null);
        }
    }

    /// <summary>Runs the continuations of the count on the thread of <see cref="Drive{TResult}"/>.</summary>
    private sealed class OneThreadContext : SynchronizationContext, IDisposable
    {
        private readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> queue = [];

        public override void Post(SendOrPostCallback d, object? state) => queue.Add((d, state));

        public void RunQueued()
        {
            while (queue.TryTake(out var work))
            {
                work.Callback(work.State);
            }
        }

        public void RunNext(TimeSpan limit)
        {
            if (!queue.TryTake(out var work, limit))
            {
                throw new InvalidOperationException("The count waited for something other than a read.");
            }

            work.Callback(work.State);
        }

        public void Dispose() => queue.Dispose();
    }
}
