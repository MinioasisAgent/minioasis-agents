using Microsoft.Extensions.Logging;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;
using static Minioasis.Koha.Tests.Reservations.TestDoubles.KohaHolds;

namespace Minioasis.Koha.Tests.Titles.Adapters;

/// <summary>The read of the copies that Koha's current holds name (brief 010, part 3, rule 7).</summary>
public sealed class KohaListReservedCopiesAdapterTests
{
    [Fact]
    public async Task Rule_010_7_asks_for_every_current_hold_in_one_request_without_an_embed()
    {
        using var host = new KohaTestHost(api: Answer(() => Array()));

        Assert.Empty(await ListAsync(host));

        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/holds?_per_page=-1"), request.Uri);
        Assert.False(request.Headers.Contains("x-koha-embed"));
    }

    [Fact]
    public async Task Rule_010_7_returns_the_copy_of_each_hold_that_names_one_whatever_its_title_and_status()
    {
        using var host = new KohaTestHost(api: Answer(() => Array(
            Hold(37, biblioId: 977, priority: 1),
            Hold(38, biblioId: 977, status: "W", priority: 0, itemId: 1010),
            Hold(39, biblioId: 978, priority: 1, itemId: 1020))));

        Assert.Equal([1010, 1020], (await ListAsync(host)).Order());
    }

    [Fact]
    public async Task A_hold_that_cannot_be_read_is_an_invalid_response_so_that_no_copy_is_counted_wrongly()
    {
        using var host = new KohaTestHost(api: Answer(() => Array(Hold(37), new JsonObject { ["hold_id"] = 38 })));

        Assert.Same(KohaErrorDefinitions.InvalidResponse, (await Assert.ThrowsAsync<KohaFailedException>(() => ListAsync(host))).Failure);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "koha.unavailable")]
    [InlineData(HttpStatusCode.Forbidden, "koha.authentication_failed")]
    [InlineData(HttpStatusCode.BadRequest, "koha.invalid_response")]
    public async Task Rule_010_7_each_failed_read_is_translated_as_in_brief_001(HttpStatusCode status, string code)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

        Assert.Equal(code, (await Assert.ThrowsAsync<KohaFailedException>(() => ListAsync(host))).Failure.Code);
    }

    [Fact]
    public async Task Rule_010_7_a_connection_failure_is_unavailable()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Same(KohaErrorDefinitions.Unavailable, (await Assert.ThrowsAsync<KohaFailedException>(() => ListAsync(host))).Failure);
    }

    [Fact]
    public async Task The_logs_hold_no_patron_data()
    {
        var hold = Hold(37, patronId: 9817654);
        hold["priority"] = "first";
        using var host = new KohaTestHost(api: Answer(() => Array(hold)));

        await Assert.ThrowsAsync<KohaFailedException>(() => ListAsync(host));

        Assert.Contains(host.Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.All(host.Logs.Entries, entry => Assert.DoesNotContain("9817654", entry.Message, StringComparison.Ordinal));
    }

    private static Task<IReadOnlySet<int>> ListAsync(KohaTestHost host) =>
        host.Resolve<IListReservedCopiesGateway>()
            .ListReservedCopiesAsync(TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
