using Microsoft.Extensions.Logging;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;
using static Minioasis.Koha.Tests.Reservations.TestDoubles.KohaHolds;

namespace Minioasis.Koha.Tests.Reservations.Adapters;

public sealed class KohaListReservationsToFetchAdapterTests
{
    [Fact]
    public async Task Rule_023_10_asks_for_every_current_hold_in_one_request_with_its_title_and_patron_embedded()
    {
        using var host = new KohaTestHost(api: Answer(() => Array()));

        await ListAsync(host);

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/holds?_per_page=-1"), request.Uri);
        Assert.Equal(["biblio,patron"], request.Headers.GetValues("x-koha-embed"));
    }

    [Fact]
    public async Task Rule_023_10_reads_each_hold_with_its_title_its_patron_and_whether_it_is_suspended()
    {
        var hold = Hold(37, patronId: 42, biblioId: 977, priority: 2);
        hold["biblio"] = new JsonObject { ["title"] = "The Little Prince" };
        hold["patron"] = new JsonObject { ["patron_id"] = 42, ["cardnumber"] = "1043", ["firstname"] = "Mei Ling", ["surname"] = "Tan" };
        var orphan = Hold(38, patronId: 7, biblioId: 978, status: "W", priority: 0, itemId: 1010);
        orphan["patron"] = null;
        orphan["suspended"] = true;
        using var host = new KohaTestHost(api: Answer(() => Array(hold, orphan)));

        var result = await ListAsync(host);

        Assert.Equal(2, result.Count);
        var first = result[0];
        Assert.Equal(
            (37, (int?)977, "The Little Prince", 2, (string?)null, false),
            (first.Reservation.Id.Value, first.Reservation.TitleId, first.Reservation.Title, first.Reservation.Priority, first.Reservation.Status, first.Reservation.Suspended));
        Assert.Equal((42, "1043", "Mei Ling", "Tan"), (first.Patron!.Id.Value, first.Patron.CardNumber, first.Patron.FirstName, first.Patron.LastName));
        Assert.Equal((38, "W", (int?)1010, true), (result[1].Reservation.Id.Value, result[1].Reservation.Status, result[1].Reservation.ItemId, result[1].Reservation.Suspended));
        Assert.Null(result[1].Patron);
    }

    [Fact]
    public async Task A_hold_that_cannot_be_read_is_an_invalid_response_so_that_no_title_is_left_out()
    {
        using var host = new KohaTestHost(api: Answer(() => Array(Hold(37), new JsonObject { ["hold_id"] = 38 })));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, (await Assert.ThrowsAsync<KohaFailedException>(() => ListAsync(host))).Failure);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "koha.unavailable")]
    [InlineData(HttpStatusCode.Forbidden, "koha.authentication_failed")]
    [InlineData(HttpStatusCode.BadRequest, "koha.invalid_response")]
    public async Task Rule_023_9_each_failed_read_is_translated_as_in_brief_001(HttpStatusCode status, string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

        Assert.Equal(code, (await Assert.ThrowsAsync<KohaFailedException>(() => ListAsync(host))).Failure.Code);
    }

    [Fact]
    public async Task Rule_023_9_a_connection_failure_is_unavailable()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Same(KohaErrorDefinitions.Unavailable, (await Assert.ThrowsAsync<KohaFailedException>(() => ListAsync(host))).Failure);
    }

    [Fact]
    public async Task The_logs_hold_no_patron_data()
    {
        var hold = Hold(37, patronId: 9817654);
        hold["patron"] = new JsonObject { ["patron_id"] = 9817654, ["cardnumber"] = "CARD-4417-DISTINCT", ["firstname"] = "Mei Ling" };
        hold["priority"] = "first";
        using var host = new KohaTestHost(api: Answer(() => Array(hold)));

        await Assert.ThrowsAsync<KohaFailedException>(() => ListAsync(host));

        Assert.Contains(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.All(host.Logs.Entries, entry => Assert.DoesNotContain("Mei Ling", entry.Message, StringComparison.Ordinal));
        Assert.All(host.Logs.Entries, entry => Assert.DoesNotContain("CARD-4417-DISTINCT", entry.Message, StringComparison.Ordinal));
        Assert.All(host.Logs.Entries, entry => Assert.DoesNotContain("9817654", entry.Message, StringComparison.Ordinal));
    }

    private static Task<IReadOnlyList<ReservationWithPatron>> ListAsync(KohaTestHost host) =>
        host.Resolve<IListReservationsToFetchGateway>()
            .ListReservationsAsync(TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
