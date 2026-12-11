using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Reservations.UseCases;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Reservations.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Reservations.UseCases;

public sealed class ListReadyReservationsUseCaseTests
{
    [Fact]
    public async Task Asks_koha_for_the_page_and_returns_its_total_and_its_books_with_the_patron_to_contact()
    {
        var gateway = new FakeListReadyReservationsGateway(ListReadyReservationsGatewayResult.Listed(
            57,
            [
                new ReadyReservation(
                    ReservationRecords.Id(37),
                    977,
                    "The Little Prince",
                    "MO-0001",
                    new ReadyPatron(ReservationRecords.Patron(42), "1043", "Mei Ling", "Tan", "012-3456789"),
                    new DateOnly(2026, 12, 11),
                    new DateOnly(2026, 12, 15)),
            ]));

        var result = await ExecuteAsync(gateway, "3", "25");

        Assert.Equal((3, 25), (gateway.LastPage!.Number, gateway.LastPage.Size));
        Assert.Equal(57, result.Value!.Total);
        Assert.Equal(
            new ReadyReservationResponse(
                "37",
                "977",
                "The Little Prince",
                "MO-0001",
                new ReadyPatronResponse("42", "1043", "Mei Ling Tan", "012-3456789"),
                new DateOnly(2026, 12, 11),
                new DateOnly(2026, 12, 15)),
            Assert.Single(result.Value.Reservations));
    }

    [Fact]
    public async Task A_book_whose_title_and_patron_koha_no_longer_holds_has_nulls_and_a_name_leaves_out_a_missing_part()
    {
        var gateway = new FakeListReadyReservationsGateway(ListReadyReservationsGatewayResult.Listed(
            2,
            [
                new ReadyReservation(ReservationRecords.Id(37), null, null, null, null, null, null),
                new ReadyReservation(
                    ReservationRecords.Id(38), 977, "The Little Prince", "MO-0001",
                    new ReadyPatron(ReservationRecords.Patron(42), null, null, "Tan", null), null, null),
            ]));

        var result = await ExecuteAsync(gateway, "1", "20");

        Assert.Equal(new ReadyReservationResponse("37", null, null, null, null, null, null), result.Value!.Reservations[0]);
        Assert.Equal(new ReadyPatronResponse("42", null, "Tan", null), result.Value.Reservations[1].Patron);
    }

    [Theory]
    [InlineData(null, "20")]
    [InlineData("1", null)]
    [InlineData("0", "20")]
    [InlineData("1", "101")]
    [InlineData("one", "20")]
    public async Task Rule_023_1_refuses_an_invalid_page_without_calling_koha(string? page, string? pageSize)
    {
        var gateway = new FakeListReadyReservationsGateway(ListReadyReservationsGatewayResult.Listed(0, []));

        var result = await ExecuteAsync(gateway, page, pageSize);

        Assert.Equal("reservations.invalid_page", result.Error!.Definition.Code);
        Assert.Equal("reservations.list_ready", result.Error.Operation);
        Assert.Equal(0, gateway.Calls);
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_023_9_a_failure_of_koha_is_the_masked_failure_of_brief_001(ListOutcome outcome, string code)
    {
        var result = await ExecuteAsync(
            new FakeListReadyReservationsGateway(ListReadyReservationsGatewayResult.Failed(outcome)), "1", "20");

        Assert.Null(result.Value);
        Assert.Equal(code, result.Error!.Definition.Code);
    }

    private static Task<ApplicationResult<ReadyReservationsResponse>> ExecuteAsync(
        FakeListReadyReservationsGateway gateway,
        string? page,
        string? pageSize) =>
        new ListReadyReservationsUseCase(gateway)
            .ExecuteAsync(new ListReadyReservationsRequest(page, pageSize), TestContext.Current.CancellationToken);
}
