using Microsoft.Extensions.Logging;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using Minioasis.Koha.Tests.Titles.TestDoubles;
using System.Net;
using Xunit;

namespace Minioasis.Koha.Tests.Titles.Adapters;

public sealed class KohaDeleteCopyAdapterTests
{
    [Fact]
    public async Task Sends_one_delete_for_the_item_and_a_204_is_deleted()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Status(HttpStatusCode.NoContent)));

        var outcome = await DeleteAsync(host);

        Assert.Equal(DeleteCopyOutcome.Deleted, outcome);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Delete, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/items/17"), request.Uri);
    }

    [Theory]
    [InlineData("checked_out", DeleteCopyOutcome.OnLoan)]
    [InlineData("found_hold", DeleteCopyOutcome.Reserved)]
    [InlineData("last_item_for_hold", DeleteCopyOutcome.Reserved)]
    [InlineData("item_has_holds", DeleteCopyOutcome.Reserved)]
    [InlineData("linked_analytics", DeleteCopyOutcome.Refused)]
    [InlineData("book_on_loan", DeleteCopyOutcome.Refused)]
    public async Task Rule_6_a_409_is_translated_by_its_error_code(string errorCode, DeleteCopyOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.Conflict,
            $$"""{"error":"Item could not be deleted","error_code":"{{errorCode}}"}""")));

        Assert.Equal(expected, await DeleteAsync(host));
        Assert.Single(host.Api.Requests);
    }

    /// <summary>A 409 that cannot be read, which is a refusal.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, DeleteCopyOutcome> KohaAnswers => new()
    {
        { "409 that cannot be read", () => KohaResponses.Json(HttpStatusCode.Conflict, "<html></html>", "text/html"), DeleteCopyOutcome.Refused },
    };

    /// <summary>The answers that the adapter cannot use: one status of the shared translation, and each answer that only this adapter judges.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, string> FailedAnswers => new()
    {
        { "500", () => KohaResponses.Json(HttpStatusCode.InternalServerError, """{"error":"x"}"""), "koha.unavailable" },
        { "404", () => KohaResponses.ItemNotFound(), "koha.invalid_response" },
        { "200", () => KohaResponses.Json(HttpStatusCode.OK, "{}"), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(KohaAnswers))]
    public async Task Rule_8_translates_each_other_answer_and_sends_the_deletion_once(
        string name,
        Func<HttpResponseMessage> answer,
        DeleteCopyOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var outcome = await DeleteAsync(host);

        Assert.True(expected == outcome, $"{name}: expected {expected}, got {outcome}.");
        Assert.Single(host.Api.Requests);
    }

    [Theory]
    [MemberData(nameof(FailedAnswers))]
    public async Task Rule_8_translates_each_failed_answer_and_sends_the_deletion_once(
        string name,
        Func<HttpResponseMessage> answer,
        string code)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var failure = await Assert.ThrowsAsync<KohaFailedException>(() => DeleteAsync(host));

        Assert.True(code == failure.Failure.Code, $"{name}: expected {code}, got {failure.Failure.Code}.");
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_8_a_connection_failure_is_unavailable_and_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Same(KohaErrorDefinitions.Unavailable, (await Assert.ThrowsAsync<KohaFailedException>(() => DeleteAsync(host))).Failure);
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_8_the_deadline_expiring_is_unavailable_and_the_deletion_is_not_sent_again()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaResponses.Status(HttpStatusCode.NoContent);
        });

        var pending = host.Resolve<IDeleteCopyGateway>().DeleteCopyAsync(KohaTitles.CopyId(17), CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        Assert.Same(KohaErrorDefinitions.Unavailable, (await Assert.ThrowsAsync<KohaFailedException>(() => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken))).Failure);
        Assert.Single(host.Api.Requests);
    }

    [Theory]
    [InlineData("checked_out")]
    [InlineData("item_has_holds")]
    public async Task A_refusal_that_staff_can_act_on_logs_no_warning(string errorCode)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(
            HttpStatusCode.Conflict,
            $$"""{"error":"x","error_code":"{{errorCode}}"}""")));

        await DeleteAsync(host);

        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<DeleteCopyOutcome> DeleteAsync(KohaTestHost host) =>
        host.Resolve<IDeleteCopyGateway>()
            .DeleteCopyAsync(KohaTitles.CopyId(17), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
