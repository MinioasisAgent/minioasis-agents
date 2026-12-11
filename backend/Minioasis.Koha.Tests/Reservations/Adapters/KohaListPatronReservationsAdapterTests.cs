using Microsoft.Extensions.Logging;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Outcomes;
using Minioasis.Application.Reservations.Results;
using Minioasis.Koha.Tests.Reservations.TestDoubles;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;
using static Minioasis.Koha.Tests.Reservations.TestDoubles.KohaHolds;

namespace Minioasis.Koha.Tests.Reservations.Adapters;

public sealed class KohaListPatronReservationsAdapterTests
{
    [Fact]
    public async Task Asks_for_every_current_hold_of_the_patron_with_the_title_and_the_copy_embedded()
    {
        using var host = new KohaTestHost(api: Answer(() => Array()));

        await ListAsync(host, 42);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/patrons/42/holds?_per_page=-1"), request.Uri);
        Assert.Equal(["biblio,item"], request.Headers.GetValues("x-koha-embed"));
    }

    [Fact]
    public async Task Reads_each_hold_with_its_embedded_title_and_barcode()
    {
        var waiting = Hold(37, status: "W", priority: 0, itemId: 1010, expirationDate: "2026-12-15");
        waiting["biblio"] = new JsonObject { ["title"] = "The Little Prince" };
        waiting["item"] = new JsonObject { ["external_id"] = "MO-0001" };
        var queued = Hold(38, biblioId: 979, priority: 2);
        queued["biblio"] = null;
        queued["item"] = null;
        using var host = new KohaTestHost(api: Answer(() => Array(waiting, queued)));

        var result = await ListAsync(host, 42);

        Assert.True(result.IsListed);
        var first = result.Reservations[0];
        Assert.Equal(
            (37, 42, (int?)977, "The Little Prince", new DateOnly(2026, 12, 11), "W", 0, (int?)1010, "MO-0001", (DateOnly?)new DateOnly(2026, 12, 15)),
            (first.Id.Value, first.PatronId.Value, first.TitleId, first.Title, first.ReservedOn, first.Status, first.Priority, first.ItemId, first.Barcode, first.LastDay));
        var second = result.Reservations[1];
        Assert.Equal(
            (38, (int?)979, (string?)null, (string?)null, 2, (int?)null, (string?)null, (DateOnly?)null),
            (second.Id.Value, second.TitleId, second.Title, second.Status, second.Priority, second.ItemId, second.Barcode, second.LastDay));
    }

    [Fact]
    public async Task A_404_not_found_is_a_patron_that_koha_does_not_have()
    {
        using var host = new KohaTestHost(api: Answer(() =>
            KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Patron not found","error_code":"not_found"}""")));

        var result = await ListAsync(host, 99999999);

        Assert.Equal(ListPatronReservationsOutcome.PatronNotFound, result.Outcome);
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    public static TheoryData<string, string> UnusableAnswers => new()
    {
        { "not an array", "{}" },
        { "not JSON", "<html>" },
        { "hold without a number", """[{"patron_id":42,"hold_date":"2026-12-11","priority":1,"status":null}]""" },
        { "hold without a date", """[{"hold_id":36,"patron_id":42,"priority":1,"status":null}]""" },
        { "priority that is text", """[{"hold_id":36,"patron_id":42,"hold_date":"2026-12-11","priority":"1","status":null}]""" },
        { "status that is a number", """[{"hold_id":36,"patron_id":42,"hold_date":"2026-12-11","priority":1,"status":1}]""" },
    };

    [Theory]
    [MemberData(nameof(UnusableAnswers))]
    public async Task An_answer_that_cannot_be_used_is_an_invalid_response(string name, string json)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(HttpStatusCode.OK, json)));

        var result = await ListAsync(host, 42);

        Assert.True(result.Outcome == ListPatronReservationsOutcome.InvalidResponse, $"{name}: {result.Outcome}");
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, ListPatronReservationsOutcome.Unavailable)]
    [InlineData(HttpStatusCode.Forbidden, ListPatronReservationsOutcome.AuthenticationFailed)]
    [InlineData(HttpStatusCode.BadRequest, ListPatronReservationsOutcome.InvalidResponse)]
    [InlineData(HttpStatusCode.NotFound, ListPatronReservationsOutcome.InvalidResponse)]
    public async Task Rule_023_9_each_failed_answer_is_translated_as_in_brief_001(HttpStatusCode status, ListPatronReservationsOutcome outcome)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

        var result = await ListAsync(host, 42);

        Assert.Equal(outcome, result.Outcome);
        var logged = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal((int)status, logged.Values["KohaStatus"]);
    }

    [Fact]
    public async Task Rule_023_9_a_connection_failure_is_unavailable()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        var result = await ListAsync(host, 42);

        Assert.Equal(ListPatronReservationsOutcome.Unavailable, result.Outcome);
    }

    [Fact]
    public async Task Rule_023_9_the_deadline_expiring_is_unavailable()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return Array();
        });

        var pending = host.Resolve<IListPatronReservationsGateway>().ListPatronReservationsAsync(Patron(42), CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        var result = await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
        Assert.Equal(ListPatronReservationsOutcome.Unavailable, result.Outcome);
    }

    private static Task<ListPatronReservationsGatewayResult> ListAsync(KohaTestHost host, int patronId) =>
        host.Resolve<IListPatronReservationsGateway>()
            .ListPatronReservationsAsync(Patron(patronId), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
