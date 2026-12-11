using Minioasis.Application.Reservations.Outcomes;
using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Reservations.UseCases;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Reservations.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Reservations.UseCases;

public sealed class ListPatronReservationsUseCaseTests
{
    [Fact]
    public async Task Rule_023_8_gives_each_state_with_its_place_or_its_barcode_and_last_day()
    {
        var gateway = new FakeListPatronReservationsGateway(ListPatronReservationsGatewayResult.Listed(
        [
            ReservationRecords.Reservation(36, priority: 2, reservedOn: "2026-12-08"),
            ReservationRecords.Reservation(37, status: "W", priority: 0, itemId: 1010, reservedOn: "2026-12-09", barcode: "MO-0001", lastDay: "2026-12-15"),
            ReservationRecords.Reservation(38, status: "T", priority: 0, itemId: 1011, reservedOn: "2026-12-10", barcode: "MO-0002"),
        ]));

        var result = await ExecuteAsync(gateway, "42");

        Assert.Equal(
            [
                new PatronReservationResponse("36", "977", "The Little Prince", new DateOnly(2026, 12, 8), "queued", 2, null, null),
                new PatronReservationResponse("37", "977", "The Little Prince", new DateOnly(2026, 12, 9), "readyForPickup", null, "MO-0001", new DateOnly(2026, 12, 15)),
                new PatronReservationResponse("38", "977", "The Little Prince", new DateOnly(2026, 12, 10), "settingAside", null, null, null),
            ],
            result.Value!.Reservations);
        Assert.Equal(42, gateway.LastPatronId!.Value);
    }

    [Fact]
    public async Task Orders_the_reservations_oldest_first_then_by_number()
    {
        var gateway = new FakeListPatronReservationsGateway(ListPatronReservationsGatewayResult.Listed(
        [
            ReservationRecords.Reservation(40, reservedOn: "2026-12-10"),
            ReservationRecords.Reservation(12, reservedOn: "2026-12-11"),
            ReservationRecords.Reservation(39, reservedOn: "2026-12-10"),
        ]));

        var result = await ExecuteAsync(gateway, "42");

        Assert.Equal(["39", "40", "12"], result.Value!.Reservations.Select(reservation => reservation.Id));
    }

    [Fact]
    public async Task Returns_an_empty_list_for_a_patron_without_reservations()
    {
        var result = await ExecuteAsync(new FakeListPatronReservationsGateway(ListPatronReservationsGatewayResult.Listed([])), "42");

        Assert.Empty(result.Value!.Reservations);
    }

    [Fact]
    public async Task Rule_023_1_refuses_an_invalid_patron_id_without_calling_koha()
    {
        var gateway = new FakeListPatronReservationsGateway(ListPatronReservationsGatewayResult.Listed([]));

        var result = await ExecuteAsync(gateway, "01");

        Assert.Equal("patrons.invalid_identifier", result.Error!.Definition.Code);
        Assert.Equal("reservations.list", result.Error.Operation);
        Assert.Equal(0, gateway.Calls);
    }

    [Theory]
    [InlineData(ListPatronReservationsOutcome.PatronNotFound, "patrons.not_found")]
    [InlineData(ListPatronReservationsOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListPatronReservationsOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListPatronReservationsOutcome.Unavailable, "koha.unavailable")]
    public async Task Each_failure_of_koha_gives_its_error_and_no_reservations(ListPatronReservationsOutcome outcome, string code)
    {
        var result = await ExecuteAsync(
            new FakeListPatronReservationsGateway(ListPatronReservationsGatewayResult.Failed(outcome)), "77");

        Assert.Null(result.Value);
        Assert.Equal(code, result.Error!.Definition.Code);
        if (outcome == ListPatronReservationsOutcome.PatronNotFound)
        {
            Assert.Equal("77", result.Error.Metadata["id"]);
        }
    }

    private static Task<ApplicationResult<PatronReservationsResponse>> ExecuteAsync(FakeListPatronReservationsGateway gateway, string id) =>
        new ListPatronReservationsUseCase(gateway)
            .ExecuteAsync(new ListPatronReservationsRequest(id), TestContext.Current.CancellationToken);
}
