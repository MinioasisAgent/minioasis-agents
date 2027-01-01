using Minioasis.Telegram.Tests.TestDoubles;
using System.Collections.Concurrent;
using Xunit;

namespace Minioasis.Telegram.Tests;

[Collection(TelegramDatabaseCollection.Name)]
public sealed class TelegramDatabaseSetupTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await TestTelegramDatabase.ResetAsync();

    /// <summary>The database must exist again for the next test, also when this one failed.</summary>
    public async ValueTask DisposeAsync() => await TestTelegramDatabase.ResetAsync();

    [Fact]
    public async Task Rule_062_9_the_setup_tries_again_every_5_seconds_until_MariaDB_answers_and_then_creates_the_table()
    {
        await TestTelegramDatabase.ExecuteAsync($"DROP DATABASE {TelegramChatStore.DatabaseName}");
        var clock = new ImpatientClock();
        using var setup = TestTelegramDatabase.Setup(clock);

        await setup.StartAsync(TestContext.Current.CancellationToken);
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (clock.Waits.Count < 2)
        {
            Assert.True(DateTime.UtcNow < deadline, "The setup did not try again.");
            Assert.False(setup.Completed.IsCompleted);
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        // Each statement of the test creates the database first when it is missing.
        await TestTelegramDatabase.ExecuteAsync("SELECT 1");
        await setup.Completed.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.All(clock.Waits, wait => Assert.Equal(TimeSpan.FromSeconds(5), wait));
        Assert.Empty(await TestTelegramDatabase.Store().ListAsync(TestContext.Current.CancellationToken));
    }

    /// <summary>A clock that records how long each wait should be, and ends it after 20 milliseconds.</summary>
    private sealed class ImpatientClock : TimeProvider
    {
        public ConcurrentQueue<TimeSpan> Waits { get; } = new();

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Waits.Enqueue(dueTime);
            return base.CreateTimer(callback, state, TimeSpan.FromMilliseconds(20), period);
        }
    }
}
