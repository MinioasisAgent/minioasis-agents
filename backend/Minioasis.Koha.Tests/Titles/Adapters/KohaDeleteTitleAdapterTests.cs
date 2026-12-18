using Microsoft.Extensions.Logging;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using Minioasis.Koha.Tests.Titles.TestDoubles;
using System.Net;
using Xunit;

namespace Minioasis.Koha.Tests.Titles.Adapters;

public sealed class KohaDeleteTitleAdapterTests
{
    [Fact]
    public async Task Sends_one_delete_for_the_record_and_a_204_without_a_body_is_deleted()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Status(HttpStatusCode.NoContent)));

        var outcome = await DeleteAsync(host);

        Assert.Equal(DeleteTitleOutcome.Deleted, outcome);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Delete, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/biblios/42"), request.Uri);
    }

    /// <summary>The answers that staff can act on: a title with copies and a title that Koha does not have.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, DeleteTitleOutcome> KohaAnswers => new()
    {
        { "409", () => KohaResponses.Json(HttpStatusCode.Conflict, """{"error":"This Biblio has items attached, please delete them first before deleting this biblio"}"""), DeleteTitleOutcome.HasCopies },
        { "404", () => KohaTitles.BiblioNotFound(), DeleteTitleOutcome.NotFound },
    };

    /// <summary>The answers that the adapter cannot use: one status of the shared translation, and each answer that only this adapter judges.</summary>
    public static TheoryData<string, Func<HttpResponseMessage>, string> FailedAnswers => new()
    {
        { "500", () => KohaResponses.Status(HttpStatusCode.InternalServerError), "koha.unavailable" },
        { "400", () => KohaResponses.Json(HttpStatusCode.BadRequest, """{"error":"x"}"""), "koha.invalid_response" },
        { "200", () => KohaResponses.Json(HttpStatusCode.OK, "{}"), "koha.invalid_response" },
    };

    [Theory]
    [MemberData(nameof(KohaAnswers))]
    public async Task Rules_7_and_8_translate_each_answer_of_koha_and_send_the_deletion_once(
        string name,
        Func<HttpResponseMessage> answer,
        DeleteTitleOutcome expected)
    {
        using var host = new KohaTestHost(api: Answer(answer));

        var outcome = await DeleteAsync(host);

        Assert.True(expected == outcome, $"{name}: expected {expected}, got {outcome}.");
        Assert.Single(host.Api.Requests);
    }

    [Theory]
    [MemberData(nameof(FailedAnswers))]
    public async Task Rules_7_and_8_translate_each_failed_answer_and_send_the_deletion_once(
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

        var pending = host.Resolve<IDeleteTitleGateway>().DeleteTitleAsync(KohaTitles.Id(42), CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        Assert.Same(KohaErrorDefinitions.Unavailable, (await Assert.ThrowsAsync<KohaFailedException>(() => pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken))).Failure);
        Assert.Single(host.Api.Requests);
    }

    [Theory]
    [InlineData(HttpStatusCode.Conflict)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task An_outcome_that_staff_can_act_on_logs_no_warning(HttpStatusCode status)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"x"}""")));

        await DeleteAsync(host);

        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(
        Func<HttpResponseMessage> answer) =>
        (_, _) => Task.FromResult(answer());

    private static Task<DeleteTitleOutcome> DeleteAsync(KohaTestHost host) =>
        host.Resolve<IDeleteTitleGateway>()
            .DeleteTitleAsync(KohaTitles.Id(42), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
