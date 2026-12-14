using Minioasis.Files.Tests.Shared.TestDoubles;
using Xunit;

namespace Minioasis.Files.Tests.Shared.Storage;

/// <summary>
/// The two failures that the real storage cannot produce on demand, through a connection double (TS-004): a storage
/// that does not answer within the deadline of ten seconds, and a connection that is lost during a request. The file
/// layer that covers and portraits share handles both.
/// </summary>
public sealed class FileStorageConnectionTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(5);

    private readonly FakeTimeProvider time = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static TheoryData<string> Calls => ["store", "read", "delete"];

    [Theory]
    [MemberData(nameof(Calls))]
    public async Task Reports_a_storage_that_does_not_answer_within_ten_seconds_as_unavailable(string call)
    {
        var connection = new HandlerHttpClientFactory(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage();
        });
        using var storage = TestStorage.FileStorage(timeProvider: time, httpClientFactory: connection);

        var running = Run(storage, call, CancellationToken.None);
        await time.WaitForPendingTimersAsync(1);
        time.Advance(TimeSpan.FromSeconds(10) - TimeSpan.FromTicks(1));
        await Task.Delay(50, Token);
        Assert.False(running.IsCompleted);

        time.Advance(TimeSpan.FromTicks(1));
        Assert.Equal("Unavailable", await running.WaitAsync(Limit, Token));
        Assert.Equal(1, connection.Requests);
    }

    [Theory]
    [MemberData(nameof(Calls))]
    public async Task Reports_a_connection_lost_during_the_request_as_unavailable(string call)
    {
        var connection = new HandlerHttpClientFactory((_, _) =>
            Task.FromException<HttpResponseMessage>(new HttpRequestException(
                HttpRequestError.ResponseEnded,
                "The response ended prematurely.",
                new IOException("The connection was reset."))));
        using var storage = TestStorage.FileStorage(timeProvider: time, httpClientFactory: connection);

        Assert.Equal("Unavailable", await Run(storage, call, Token).WaitAsync(Limit, Token));
        Assert.Equal(1, connection.Requests);
    }

    [Fact]
    public async Task Lets_the_callers_cancellation_during_a_request_travel_up_as_a_cancellation()
    {
        var connection = new HandlerHttpClientFactory(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage();
        });
        using var storage = TestStorage.FileStorage(timeProvider: time, httpClientFactory: connection);
        using var caller = new CancellationTokenSource();

        var running = Run(storage, "read", caller.Token);
        await time.WaitForPendingTimersAsync(1);
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running.WaitAsync(Limit, Token));
    }

    private static async Task<string> Run(TestFileStorage storage, string call, CancellationToken cancellationToken)
    {
        const string key = "folder/4201.txt";
        return call switch
        {
            "store" => (await storage.PutFileAsync(key, new byte[100], "text/plain", cancellationToken)).ToString(),
            "read" => (await storage.GetFileAsync(key, cancellationToken)).Outcome.ToString(),
            _ => (await storage.DeleteFileAsync(key, cancellationToken)).ToString(),
        };
    }
}
