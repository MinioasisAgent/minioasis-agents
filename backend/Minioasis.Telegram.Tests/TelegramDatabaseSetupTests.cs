using Microsoft.Extensions.Logging;
using Minioasis.Telegram.Tests.TestDoubles;
using MySqlConnector;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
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

    /// <summary>
    /// The maintainer looks for a wrong password in the log (docs/deploying.md, section 6), also when MariaDB could not
    /// be reached at first.
    /// </summary>
    [Fact]
    public async Task A_failure_is_logged_once_until_its_cause_changes_and_never_with_the_password()
    {
        const string WrongPassword = "a-wrong-password";
        // The port refuses every connection until the socket listens; then it passes each one on to the real MariaDB.
        using var port = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        port.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        var clock = new ImpatientClock();
        var log = new ErrorLog();
        using var setup = new TelegramDatabaseSetup(
            new TelegramChatStore(TestTelegramDatabase.Host, (ushort)((IPEndPoint)port.LocalEndPoint!).Port, WrongPassword),
            clock,
            log);

        await setup.StartAsync(TestContext.Current.CancellationToken);
        await WaitForAsync(() => clock.Waits.Count >= 3);
        Assert.Equal([MySqlErrorCode.UnableToConnectToHost], log.Causes);

        port.Listen();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var relay = RelayToMariaDbAsync(port, stop.Token);
        await WaitForAsync(() => log.Errors.Count >= 2);
        var failures = clock.Waits.Count;
        await WaitForAsync(() => clock.Waits.Count >= failures + 3);
        await setup.StopAsync(TestContext.Current.CancellationToken);
        await stop.CancelAsync();
        await relay.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal([MySqlErrorCode.UnableToConnectToHost, MySqlErrorCode.AccessDenied], log.Causes);
        Assert.All(log.Errors, error => Assert.DoesNotContain(WrongPassword, error.Text, StringComparison.Ordinal));
    }

    /// <summary>Waits until <paramref name="condition"/> holds, and fails the test after ten seconds (TS-007).</summary>
    private static async Task WaitForAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "The condition did not hold within ten seconds.");
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Passes each connection to <paramref name="port"/> on to the real MariaDB, one after the other.</summary>
    private static async Task RelayToMariaDbAsync(Socket port, CancellationToken cancellationToken)
    {
        try
        {
            while (true)
            {
                await using var client = new NetworkStream(await port.AcceptAsync(cancellationToken), ownsSocket: true);
                using var database = new TcpClient();
                await database.ConnectAsync(TestTelegramDatabase.Host, TestTelegramDatabase.Port, cancellationToken);
                await using var server = database.GetStream();
                await Task.WhenAny(client.CopyToAsync(server, cancellationToken), server.CopyToAsync(client, cancellationToken));
            }
        }
        catch (OperationCanceledException)
        {
            // The test has seen what it needs.
        }
    }

    /// <summary>Keeps the text and the exception of every error that is logged.</summary>
    private sealed class ErrorLog : ILogger<TelegramDatabaseSetup>
    {
        public ConcurrentQueue<(string Text, Exception? Exception)> Errors { get; } = new();

        public IEnumerable<MySqlErrorCode?> Causes => Errors.Select(error => (error.Exception as MySqlException)?.ErrorCode);

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel >= LogLevel.Error)
            {
                Errors.Enqueue(($"{formatter(state, exception)} {exception}", exception));
            }
        }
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
