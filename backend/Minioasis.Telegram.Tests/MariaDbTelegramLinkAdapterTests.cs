using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.TelegramLinks.Outcomes;
using Minioasis.Telegram.Tests.TestDoubles;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Xunit;

namespace Minioasis.Telegram.Tests;

[Collection(TelegramDatabaseCollection.Name)]
public sealed class MariaDbTelegramLinkAdapterTests : IAsyncLifetime
{
    private static readonly ListPage FirstPage = ListPage.TryCreate(1, 20, out var page) ? page : throw new InvalidOperationException();

    public async ValueTask InitializeAsync() => await TestTelegramDatabase.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Lists_and_removes_a_link_and_then_reports_it_as_not_found()
    {
        var store = TestTelegramDatabase.Store();
        await store.AddAsync(10, 77, DateTimeOffset.UnixEpoch, Cancellation);
        var adapter = Adapter(store);

        Assert.Equal(10, Assert.Single((await adapter.ListAsync(null, FirstPage, Cancellation))!.Entries).ChatId);
        var removed = await adapter.RemoveAsync(10, Cancellation);
        Assert.Equal((RemoveTelegramLinkOutcome.Removed, 77), (removed.Outcome, removed.PatronNumber));
        Assert.Equal(RemoveTelegramLinkOutcome.NotFound, (await adapter.RemoveAsync(10, Cancellation)).Outcome);
    }

    [Fact]
    public async Task An_error_of_MariaDB_is_unavailable()
    {
        await TestTelegramDatabase.ExecuteAsync("DROP TABLE telegram_chat");

        await AssertUnavailableAsync(Adapter(TestTelegramDatabase.Store()));
    }

    [Fact]
    public async Task A_MariaDB_that_cannot_be_reached_is_unavailable() =>
        await AssertUnavailableAsync(Adapter(TestTelegramDatabase.UnreachableStore()));

    [Fact]
    public async Task A_MariaDB_that_refuses_the_password_is_unavailable_and_the_log_does_not_hold_it()
    {
        var logs = new ListLogger();

        await AssertUnavailableAsync(new MariaDbTelegramLinkAdapter(
            new TelegramChatStore(TestTelegramDatabase.Host, TestTelegramDatabase.Port, "a-wrong-password"),
            logs));

        Assert.Equal(2, logs.Texts.Count);
        Assert.All(logs.Texts, text => Assert.DoesNotContain("a-wrong-password", text, StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_database_that_is_not_configured_is_unavailable() => await AssertUnavailableAsync(Adapter(null));

    /// <summary>A listener that accepts the connection and never answers stands in for a MariaDB that hangs.</summary>
    [Fact]
    public async Task A_MariaDB_that_does_not_answer_in_time_is_unavailable_within_seconds()
    {
        using var silent = new TcpListener(IPAddress.Loopback, 0);
        silent.Start();
        var port = (ushort)((IPEndPoint)silent.LocalEndpoint).Port;
        var adapter = Adapter(new TelegramChatStore(TestTelegramDatabase.Host, port, TestTelegramDatabase.Password));
        var started = Stopwatch.GetTimestamp();

        var result = await adapter.RemoveAsync(10, Cancellation).WaitAsync(TimeSpan.FromSeconds(20), Cancellation);

        Assert.Equal(RemoveTelegramLinkOutcome.Unavailable, result.Outcome);
        Assert.InRange(Stopwatch.GetElapsedTime(started), TimeSpan.Zero, TimeSpan.FromSeconds(10));
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static MariaDbTelegramLinkAdapter Adapter(TelegramChatStore? store) =>
        new(store, NullLogger<MariaDbTelegramLinkAdapter>.Instance);

    private static async Task AssertUnavailableAsync(MariaDbTelegramLinkAdapter adapter)
    {
        Assert.Null(await adapter.ListAsync(null, FirstPage, Cancellation));
        Assert.Equal(RemoveTelegramLinkOutcome.Unavailable, (await adapter.RemoveAsync(10, Cancellation)).Outcome);
    }

    private sealed class ListLogger : ILogger<MariaDbTelegramLinkAdapter>
    {
        public List<string> Texts { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Texts.Add($"{formatter(state, exception)} {exception}");
    }
}
