using Minioasis.Application.Reservations.Errors;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Reservations.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Reservations.TestDoubles;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Reservations.UseCases;

/// <summary>The read of a title's reservations for the notices of brief 038 (part 3, "Koha operations").</summary>
public sealed class ListTitleReservationsUseCaseTests
{
    [Fact]
    public async Task Lists_every_patrons_reservation_of_the_title_with_its_state_place_last_day_and_suspension()
    {
        var shelf = new FakeTitleShelfGateway();
        shelf.Copies[977] = new TitleCopies("The Little Prince", [ReservationRecords.Copy(1010)]);
        shelf.Reservations[977] =
        [
            ReservationRecords.Reservation(30, patronId: 7, status: "W", priority: 0, lastDay: "2026-12-31"),
            ReservationRecords.Reservation(31, patronId: 8, priority: 1, suspended: true),
            ReservationRecords.Reservation(32, patronId: 9, priority: 2),
        ];

        var result = await ExecuteAsync(shelf, "977");

        Assert.Equal("The Little Prince", result.Value!.Title);
        Assert.Equal(
            [
                new TitleReservationResponse("30", "7", ReservationStates.ReadyForPickup, null, new DateOnly(2026, 12, 31), false),
                new TitleReservationResponse("31", "8", ReservationStates.Queued, 1, null, true),
                new TitleReservationResponse("32", "9", ReservationStates.Queued, 2, null, false),
            ],
            result.Value.Reservations);
        Assert.Equal(["copies 977", "reservations 977"], shelf.Calls);
    }

    [Fact]
    public async Task A_title_that_koha_does_not_hold_is_not_found()
    {
        var result = await ExecuteAsync(new FakeTitleShelfGateway(), "977");

        Assert.Same(ReservationErrorDefinitions.TitleNotFound, result.Error!.Definition);
    }

    [Fact]
    public async Task An_invalid_title_id_is_refused_without_calling_koha()
    {
        var shelf = new FakeTitleShelfGateway();

        var result = await ExecuteAsync(shelf, "0");

        Assert.Equal("reservations.invalid_identifier", result.Error!.Definition.Code);
        Assert.Empty(shelf.Calls);
    }

    [Fact]
    public async Task A_failure_of_koha_is_thrown()
    {
        var shelf = new FakeTitleShelfGateway { Failure = KohaFailure.Unavailable() };

        await Assert.ThrowsAsync<KohaFailedException>(() => ExecuteAsync(shelf, "977"));
    }

    private static Task<ApplicationResult<TitleReservationsResponse>> ExecuteAsync(FakeTitleShelfGateway shelf, string titleId) =>
        new ListTitleReservationsUseCase(shelf).ExecuteAsync(new ListTitleReservationsRequest(titleId), TestContext.Current.CancellationToken);
}
