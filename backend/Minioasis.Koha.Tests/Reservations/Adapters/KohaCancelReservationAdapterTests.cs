using Microsoft.Extensions.Logging;
using Minioasis.Application.Reservations.Abstractions;
using Minioasis.Application.Reservations.Outcomes;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using Xunit;
using static Minioasis.Koha.Tests.Reservations.TestDoubles.KohaHolds;

namespace Minioasis.Koha.Tests.Reservations.Adapters;

public sealed class KohaCancelReservationAdapterTests
{
    [Fact]
    public async Task Rule_023_7_deletes_the_hold_once_and_a_204_is_cancelled()
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Status(HttpStatusCode.NoContent)));

        var outcome = await CancelAsync(host, 36);

        Assert.Equal(CancelReservationOutcome.Cancelled, outcome);
        var request = Assert.Single(host.Api.Requests);
        Assert.Equal(HttpMethod.Delete, request.Method);
        Assert.Equal(new Uri("https://koha.test/api/v1/holds/36"), request.Uri);
        Assert.Null(request.Body);
    }

    [Fact]
    public async Task Rule_023_7_a_404_not_found_is_a_reservation_that_no_longer_exists()
    {
        using var host = new KohaTestHost(api: Answer(() =>
            KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Hold not found","error_code":"not_found"}""")));

        Assert.Equal(CancelReservationOutcome.NotFound, await CancelAsync(host, 36));
        Assert.DoesNotContain(host.Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, CancelReservationOutcome.Unavailable)]
    [InlineData(HttpStatusCode.Unauthorized, CancelReservationOutcome.AuthenticationFailed)]
    [InlineData(HttpStatusCode.Conflict, CancelReservationOutcome.InvalidResponse)]
    [InlineData(HttpStatusCode.NotFound, CancelReservationOutcome.InvalidResponse)]
    [InlineData(HttpStatusCode.OK, CancelReservationOutcome.InvalidResponse)]
    public async Task Rule_023_9_each_other_answer_is_translated_as_in_brief_001_and_not_repeated(HttpStatusCode status, CancelReservationOutcome outcome)
    {
        using var host = new KohaTestHost(api: Answer(() => KohaResponses.Json(status, """{"error":"Something went wrong"}""")));

        Assert.Equal(outcome, await CancelAsync(host, 36));
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_023_9_a_connection_failure_is_unavailable_and_not_repeated()
    {
        using var host = new KohaTestHost(api: (_, _) => KohaResponses.ConnectionFailure());

        Assert.Equal(CancelReservationOutcome.Unavailable, await CancelAsync(host, 36));
        Assert.Single(host.Api.Requests);
    }

    [Fact]
    public async Task Rule_023_9_the_deadline_expiring_is_unavailable()
    {
        using var host = new KohaTestHost(api: async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return KohaResponses.Status(HttpStatusCode.NoContent);
        });

        var pending = host.Resolve<ICancelReservationGateway>().CancelReservationAsync(Reservation(36), CancellationToken.None);
        await Wait.UntilAsync(() => host.Api.Requests.Count == 1);
        host.Time.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal(CancelReservationOutcome.Unavailable, await pending.WaitAsync(Wait.Limit, TestContext.Current.CancellationToken));
    }

    private static Task<CancelReservationOutcome> CancelAsync(KohaTestHost host, int reservationId) =>
        host.Resolve<ICancelReservationGateway>()
            .CancelReservationAsync(Reservation(reservationId), TestContext.Current.CancellationToken)
            .WaitAsync(Wait.Limit, TestContext.Current.CancellationToken);
}
