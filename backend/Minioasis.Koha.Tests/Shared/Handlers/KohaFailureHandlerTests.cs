using Microsoft.Extensions.Logging;
using Minioasis.Application.Items.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Koha.Shared.Handlers;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using Xunit;

namespace Minioasis.Koha.Tests.Shared.Handlers;

/// <summary>
/// The one place that turns a failure of the connection into a <see cref="KohaFailedException"/> (CD-006), shown
/// through the read of an item, because every adapter sends its requests through the same client: no token and a 401
/// after the one retry are an authentication failure (EX-009, EX-013), and no connection, a body cut off, or the
/// deadline (EX-011) mean that Koha is unavailable. The caller's own cancellation is not a failure (ER-009, EX-012).
/// </summary>
public sealed class KohaFailureHandlerTests
{
    [Fact]
    public async Task A_connection_failure_is_unavailable_keeps_its_cause_and_logs_one_warning()
    {
        using var host = new KohaTestHost(api: (_, _) => Task.FromException<HttpResponseMessage>(
            new HttpRequestException(HttpRequestError.ConnectionError, "Connection refused.")));

        var failure = await FailureAsync(host);

        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
        Assert.IsType<HttpRequestException>(failure.InnerException);
        var warning = Assert.Single(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
        Assert.Equal(typeof(KohaFailureHandler).FullName, warning.Category);
        Assert.Equal("koha.unavailable", warning.Values["ErrorCode"]);
    }

    [Fact]
    public async Task A_response_that_is_cut_off_is_unavailable()
    {
        using var host = new KohaTestHost(api: Answer(() => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(new CutOffStream("""{"item_id":12,"bibl""")),
        }));

        var failure = await FailureAsync(host);

        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
    }

    [Fact]
    public async Task The_deadline_expiring_while_the_request_is_sent_is_unavailable()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaResponses.Item(12, 7, null, null);
        });

        var pending = GetItemAsync(host, CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(
            () => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
        Assert.IsType<TimeoutException>(failure.InnerException);
    }

    [Fact]
    public async Task The_deadline_expiring_while_the_token_is_requested_is_unavailable_and_nothing_is_sent()
    {
        using var host = new KohaTestHost(oauth: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaResponses.Token();
        });

        var pending = GetItemAsync(host, CancellationToken.None);
        await Wait.UntilAsync(() => host.OAuth.Requests.Count == 1);
        await host.Time.WaitForPendingTimersAsync(2);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(
            () => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
        Assert.IsType<TimeoutException>(failure.InnerException);
        Assert.Empty(host.Api.Requests);
    }

    [Fact]
    public async Task One_deadline_of_10_seconds_covers_the_token_the_request_and_the_retry()
    {
        var tokenGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var issued = 0;
        var calls = 0;
        using var host = new KohaTestHost(
            oauth: async (_, _) =>
            {
                if (Interlocked.Increment(ref issued) == 1)
                {
                    await tokenGate.Task;
                }

                return KohaResponses.Token(token: $"token-{issued}");
            },
            api: async (_, token) =>
            {
                if (Interlocked.Increment(ref calls) == 1)
                {
                    return KohaResponses.Json(HttpStatusCode.Unauthorized, "{}", KohaResponses.Utf8WithoutHyphen);
                }

                await Task.Delay(Timeout.Infinite, token);
                return KohaResponses.Item(12, 7, null, null);
            });

        var pending = GetItemAsync(host, CancellationToken.None);
        await Wait.UntilAsync(() => host.OAuth.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(6));
        tokenGate.SetResult();
        await Wait.UntilAsync(() => host.Api.Requests.Count == 2);

        host.Time.Advance(TimeSpan.FromSeconds(4) - TimeSpan.FromTicks(1));
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.False(pending.IsCompleted);

        host.Time.Advance(TimeSpan.FromTicks(1));
        var failure = await Assert.ThrowsAsync<KohaFailedException>(
            () => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.Same(KohaErrorDefinitions.Unavailable, failure.Failure);
    }

    [Fact]
    public async Task No_token_is_an_authentication_failure_without_its_cause_and_nothing_is_sent()
    {
        using var host = new KohaTestHost(oauth: (_, _) => Task.FromResult(
            KohaResponses.Json(HttpStatusCode.Forbidden, """{"error":"access_denied"}""", KohaResponses.Utf8WithoutHyphen)));

        var failure = await FailureAsync(host);

        Assert.Same(KohaErrorDefinitions.AuthenticationFailed, failure.Failure);
        Assert.Null(failure.InnerException);
        Assert.Empty(host.Api.Requests);
    }

    [Fact]
    public async Task A_401_after_the_one_retry_is_an_authentication_failure()
    {
        using var host = new KohaTestHost(api: Answer(() =>
            KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Invalid token"}""", KohaResponses.Utf8WithoutHyphen)));

        var failure = await FailureAsync(host);

        Assert.Same(KohaErrorDefinitions.AuthenticationFailed, failure.Failure);
        Assert.Equal(2, host.Api.Requests.Count);
    }

    [Fact]
    public async Task One_401_and_a_new_token_still_reads_the_item()
    {
        var answers = new Queue<HttpResponseMessage>(
        [
            KohaResponses.Json(HttpStatusCode.Unauthorized, """{"error":"Token expired"}""", KohaResponses.Utf8WithoutHyphen),
            KohaResponses.Item(12, 7, "BC-1", "QA 76"),
        ]);
        using var host = new KohaTestHost(api: Answer(answers.Dequeue));

        var item = await GetItemAsync(host, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);

        Assert.Equal("12", item?.Id);
        Assert.Equal(2, host.OAuth.Requests.Count);
    }

    [Fact]
    public async Task The_callers_cancellation_during_the_request_travels_up_and_logs_no_failure()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaResponses.Item(12, 7, null, null);
        });
        using var caller = new CancellationTokenSource();

        var pending = GetItemAsync(host, caller.Token);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        await caller.CancelAsync();

        var cancellation = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.Equal(caller.Token, cancellation.CancellationToken);
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task The_callers_cancellation_during_the_token_request_travels_up_and_logs_no_failure()
    {
        using var host = new KohaTestHost(oauth: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaResponses.Token();
        });
        using var caller = new CancellationTokenSource();

        var pending = GetItemAsync(host, caller.Token);
        await Wait.UntilAsync(() => host.OAuth.Requests.Count == 1);
        await caller.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<KohaFailedException> FailureAsync(KohaTestHost host) =>
        Assert.ThrowsAsync<KohaFailedException>(() => GetItemAsync(host, TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));

    private static Task<Application.Items.Responses.GetItemResponse?> GetItemAsync(KohaTestHost host, CancellationToken cancellationToken)
    {
        Assert.True(ItemId.TryCreate("12", out var itemId));
        return host.CreateGateway().GetItemAsync(itemId, cancellationToken);
    }

    /// <summary>A body that ends with an I/O error part of the way through, as when the connection drops.</summary>
    private sealed class CutOffStream(string start) : MemoryStream(System.Text.Encoding.UTF8.GetBytes(start))
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var read = await base.ReadAsync(buffer, cancellationToken);
            return read > 0 ? read : throw new IOException("The response ended prematurely.");
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
    }
}
