using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Reservations.UseCases;
using Minioasis.Application.Returns.Models;
using Minioasis.Application.Returns.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Reservations.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Reservations.UseCases;

public sealed class ListReservationsToFetchUseCaseTests
{
    private static readonly ReturnPatron Mei = new(ReservationRecords.Patron(42), "1043", "Mei Ling", "Tan");
    private static readonly ReturnPatron Ali = new(ReservationRecords.Patron(7), "1007", "Ali", null);

    [Fact]
    public async Task Rule_023_10_a_title_with_copies_on_the_shelf_gives_one_row_with_their_barcodes_and_the_first_patron_in_the_queue()
    {
        // Patron 7 is first in the queue (priority 1) although patron 42 reserved earlier; 1010 is on loan, 1011 is
        // lost, 1012 and 1013 are on the shelf.
        var reservations = new FakeListReservationsToFetchGateway(
            new ReservationWithPatron(ReservationRecords.Reservation(31, patronId: 42, priority: 2, reservedOn: "2026-12-01"), Mei),
            new ReservationWithPatron(ReservationRecords.Reservation(30, patronId: 7, priority: 1, reservedOn: "2026-12-05"), Ali));
        var shelf = Shelf((977, new TitleCopies("The Little Prince",
        [
            ReservationRecords.Copy(1010),
            ReservationRecords.Copy(1011, lost: 1, checkedOut: false),
            ReservationRecords.Copy(1012, checkedOut: false),
            ReservationRecords.Copy(1013, checkedOut: false),
        ])));

        var result = await ExecuteAsync(reservations, shelf, "1", "20");

        Assert.Equal(1, result.Value!.Total);
        var row = Assert.Single(result.Value.Titles);
        Assert.Equal("977", row.TitleId);
        Assert.Equal("The Little Prince", row.Title);
        Assert.Equal(["MO-1012", "MO-1013"], row.Barcodes);
        Assert.Equal(new ReturnPersonResponse("7", "1007", "Ali"), row.Patron);
        Assert.Equal(new DateOnly(2026, 12, 5), row.ReservedOn);
        Assert.Equal(["copies 977"], shelf.Calls);
    }

    [Fact]
    public async Task Rule_023_10_a_copy_that_any_reservation_names_is_not_on_the_shelf_and_a_title_without_such_a_copy_gives_no_row()
    {
        // 1012 is set aside for reservation 32, so title 977 has no copy on the shelf.
        var reservations = new FakeListReservationsToFetchGateway(
            new ReservationWithPatron(ReservationRecords.Reservation(30, patronId: 7), Ali),
            new ReservationWithPatron(ReservationRecords.Reservation(32, patronId: 42, status: "W", itemId: 1012), Mei));
        var shelf = Shelf((977, new TitleCopies("The Little Prince", [ReservationRecords.Copy(1010), ReservationRecords.Copy(1012, checkedOut: false)])));

        var result = await ExecuteAsync(reservations, shelf, "1", "20");

        Assert.Equal(0, result.Value!.Total);
        Assert.Empty(result.Value.Titles);
    }

    [Fact]
    public async Task Rule_023_10_only_reservations_in_the_queue_that_are_not_suspended_make_a_title_count()
    {
        // Title 977 has only a suspended reservation, and title 978 only one that is ready for pickup; neither is read.
        var reservations = new FakeListReservationsToFetchGateway(
            new ReservationWithPatron(ReservationRecords.Reservation(30, suspended: true), Mei),
            new ReservationWithPatron(ReservationRecords.Reservation(31, titleId: 978, status: "W", itemId: 2000), Ali));
        var shelf = Shelf(
            (977, new TitleCopies("A", [ReservationRecords.Copy(1012, checkedOut: false)])),
            (978, new TitleCopies("B", [ReservationRecords.Copy(2001, checkedOut: false)])));

        var result = await ExecuteAsync(reservations, shelf, "1", "20");

        Assert.Equal(0, result.Value!.Total);
        Assert.Empty(shelf.Calls);
    }

    [Fact]
    public async Task Rule_023_10_holds_are_kept_by_their_exact_title_number_and_each_title_is_read_once()
    {
        // Titles 86 and 866: each keeps only its own reservations and its own copies.
        var reservations = new FakeListReservationsToFetchGateway(
            new ReservationWithPatron(ReservationRecords.Reservation(30, patronId: 7, titleId: 86, reservedOn: "2026-12-02"), Ali),
            new ReservationWithPatron(ReservationRecords.Reservation(31, patronId: 42, titleId: 866, reservedOn: "2026-12-01"), Mei),
            new ReservationWithPatron(ReservationRecords.Reservation(33, patronId: 9, titleId: 866, priority: 2, reservedOn: "2026-12-03"), null),
            new ReservationWithPatron(ReservationRecords.Reservation(32, patronId: 8, titleId: 86, status: "W", itemId: 1012), null));
        var shelf = Shelf(
            (86, new TitleCopies("Eighty-six", [ReservationRecords.Copy(1012, checkedOut: false), ReservationRecords.Copy(1013, checkedOut: false)])),
            (866, new TitleCopies("Eight hundred sixty-six", [ReservationRecords.Copy(1012 + 1000, checkedOut: false)])));

        var result = await ExecuteAsync(reservations, shelf, "1", "20");

        Assert.Equal(2, result.Value!.Total);
        Assert.Equal(["866", "86"], result.Value.Titles.Select(row => row.TitleId));
        Assert.Equal(["MO-2012"], result.Value.Titles[0].Barcodes);
        Assert.Equal("42", result.Value.Titles[0].Patron!.Id);
        Assert.Equal(["MO-1013"], result.Value.Titles[1].Barcodes);
        Assert.Equal(2, shelf.Calls.Count);
    }

    [Fact]
    public async Task Rule_023_10_a_deleted_title_gives_no_row_and_a_patron_that_koha_no_longer_holds_is_null()
    {
        var reservations = new FakeListReservationsToFetchGateway(
            new ReservationWithPatron(ReservationRecords.Reservation(30, titleId: 977), null),
            new ReservationWithPatron(ReservationRecords.Reservation(31, titleId: 999), Mei));
        var shelf = Shelf((977, new TitleCopies(null, [ReservationRecords.Copy(1012, checkedOut: false)])));

        var result = await ExecuteAsync(reservations, shelf, "1", "20");

        var row = Assert.Single(result.Value!.Titles);
        Assert.Equal("977", row.TitleId);
        Assert.Equal("The Little Prince", row.Title);
        Assert.Null(row.Patron);
    }

    [Fact]
    public async Task Rule_023_10_rows_are_ordered_by_the_date_of_the_first_reservation_and_paged_in_the_backend()
    {
        var reservations = new FakeListReservationsToFetchGateway(
            [.. Enumerable.Range(1, 5).Select(day => new ReservationWithPatron(
                ReservationRecords.Reservation(30 + day, titleId: 900 + day, reservedOn: $"2026-12-{10 - day:00}"),
                Mei))]);
        var shelf = Shelf([.. Enumerable.Range(1, 5).Select(day => (900 + day, new TitleCopies($"T{day}", [ReservationRecords.Copy(1000 + day, checkedOut: false)])))]);

        var second = await ExecuteAsync(reservations, shelf, "2", "2");
        var past = await ExecuteAsync(reservations, shelf, "4", "2");

        Assert.Equal(5, second.Value!.Total);
        Assert.Equal(["903", "902"], second.Value.Titles.Select(row => row.TitleId));
        Assert.Equal(5, past.Value!.Total);
        Assert.Empty(past.Value.Titles);
    }

    [Theory]
    [InlineData(null, "20")]
    [InlineData("1", null)]
    [InlineData("0", "20")]
    [InlineData("1", "101")]
    [InlineData("one", "20")]
    public async Task Rule_023_1_refuses_an_invalid_page_without_calling_koha(string? page, string? pageSize)
    {
        var reservations = new FakeListReservationsToFetchGateway();

        var result = await ExecuteAsync(reservations, new FakeTitleShelfGateway(), page, pageSize);

        Assert.Equal("reservations.invalid_page", result.Error!.Definition.Code);
        Assert.Equal(0, reservations.Calls);
    }

    [Fact]
    public async Task Rule_023_9_a_failure_of_koha_in_a_read_of_copies_fails_the_whole_list()
    {
        var failure = new KohaFailedException(KohaErrorDefinitions.Unavailable, "Koha timed out.");
        var reservations = new FakeListReservationsToFetchGateway(
            new ReservationWithPatron(ReservationRecords.Reservation(30), Mei));

        var thrown = await Assert.ThrowsAsync<KohaFailedException>(
            () => ExecuteAsync(reservations, new FakeTitleShelfGateway { Failure = failure }, "1", "20"));

        Assert.Same(failure, thrown);
    }

    private static FakeTitleShelfGateway Shelf(params (int TitleId, TitleCopies Copies)[] titles)
    {
        var shelf = new FakeTitleShelfGateway();
        foreach (var (titleId, copies) in titles)
        {
            shelf.Copies[titleId] = copies;
        }

        return shelf;
    }

    private static Task<ApplicationResult<ReservationsToFetchResponse>> ExecuteAsync(
        FakeListReservationsToFetchGateway reservations,
        FakeTitleShelfGateway shelf,
        string? page,
        string? pageSize) =>
        new ListReservationsToFetchUseCase(reservations, shelf)
            .ExecuteAsync(new ListReservationsToFetchRequest(page, pageSize), TestContext.Current.CancellationToken);
}
