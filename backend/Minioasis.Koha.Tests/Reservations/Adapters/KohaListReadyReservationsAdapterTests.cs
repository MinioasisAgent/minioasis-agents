using Microsoft.Extensions.Logging;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;
using static Minioasis.Koha.Tests.Reservations.TestDoubles.KohaHolds;

namespace Minioasis.Koha.Tests.Reservations.Adapters;

public sealed class KohaListReadyReservationsAdapterTests
{
    [Fact]
    public async Task Asks_for_one_page_of_waiting_holds_earliest_last_day_first_with_title_copy_and_patron_embedded()
    {
        using var host = new KohaTestHost(api: Answer(() => Page("0")));

        await ListAsync(host, 3, 25);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/holds?status=W&_order_by=%2Bexpiration_date&_page=3&_per_page=25"), request.Uri);
        Assert.Equal(["biblio,item,patron"], request.Headers.GetValues("x-koha-embed"));
    }

    [Fact]
    public async Task Reads_each_book_with_its_patron_and_the_total_from_x_total_count()
    {
        var hold = Hold(37, status: "W", priority: 0, itemId: 1010, expirationDate: "2026-12-15");
        hold["biblio"] = new JsonObject { ["title"] = "The Little Prince" };
        hold["item"] = new JsonObject { ["external_id"] = "MO-0001" };
        hold["patron"] = new JsonObject
        {
            ["patron_id"] = 42,
            ["cardnumber"] = "1043",
            ["firstname"] = "Mei Ling",
            ["surname"] = "Tan",
            ["phone"] = "012-3456789",
            ["title"] = null,
        };
        var orphan = Hold(38, status: "W", priority: 0);
        orphan["biblio_id"] = null;
        orphan["biblio"] = null;
        orphan["item"] = null;
        orphan["patron"] = null;
        orphan["waiting_date"] = null;
        using var host = new KohaTestHost(api: Answer(() => Page("57", hold, orphan)));

        var result = await ListAsync(host, 1, 20);

        Assert.True(result.IsListed);
        Assert.Equal(57, result.Total);
        var first = result.Reservations[0];
        Assert.Equal(
            (37, (int?)977, "The Little Prince", "MO-0001", (DateOnly?)new DateOnly(2026, 12, 11), (DateOnly?)new DateOnly(2026, 12, 15)),
            (first.Id.Value, first.TitleId, first.Title, first.Barcode, first.ReadySince, first.LastDay));
        Assert.Equal((42, "1043", "Mei Ling", "Tan", "012-3456789"),
            (first.Patron!.Id.Value, first.Patron.CardNumber, first.Patron.FirstName, first.Patron.LastName, first.Patron.Mobile));
        var second = result.Reservations[1];
        Assert.Equal((38, (int?)null, (string?)null, (string?)null), (second.Id.Value, second.TitleId, second.Title, second.Barcode));
        Assert.Null(second.Patron);
        Assert.Null(second.ReadySince);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("many")]
    [InlineData("0")]
    public async Task An_answer_without_a_usable_total_is_an_invalid_response(string? total)
    {
        using var host = new KohaTestHost(api: Answer(() => Page(total, Hold(37, status: "W", priority: 0))));

        var result = await ListAsync(host, 1, 20);

        Assert.Equal(ListOutcome.InvalidResponse, result.Outcome);
    }

    [Fact]
    public async Task A_hold_without_a_number_is_an_invalid_response()
    {
        var hold = Hold(37, status: "W");
        hold.Remove("hold_id");
        using var host = new KohaTestHost(api: Answer(() => Page("1", hold)));

        Assert.Equal(ListOutcome.InvalidResponse, (await ListAsync(host, 1, 20)).Outcome);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, ListOutcome.Unavailable)]
    [InlineData(HttpStatusCode.Forbidden, ListOutcome.AuthenticationFailed)]
    [InlineData(HttpStatusCode.BadRequest, ListOutcome.InvalidResponse)]
    public async Task Rule_023_9_each_failed_answer_is_translated_as_in_brief_001(HttpStatusCode status, ListOutcome outcome)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

        var result = await ListAsync(host, 1, 20);

        Assert.Equal(outcome, result.Outcome);
        var logged = Assert.Single(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal((int)status, logged.Values["KohaStatus"]);
    }

    [Fact]
    public async Task Rule_023_9_a_connection_failure_is_unavailable()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Equal(ListOutcome.Unavailable, (await ListAsync(host, 1, 20)).Outcome);
    }

    private static HttpResponseMessage Page(string? total, params JsonObject[] holds)
    {
        var response = Array(holds);
        if (total is not null)
        {
            response.Headers.Add("X-Total-Count", total);
        }

        return response;
    }

    private static Task<ListReadyReservationsGatewayResult> ListAsync(KohaTestHost host, int number, int size) =>
        host.Resolve<IListReadyReservationsGateway>()
            .ListReadyReservationsAsync(
                ListPage.TryCreate(number, size, out var page) ? page : throw new ArgumentOutOfRangeException(nameof(number)),
                TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
