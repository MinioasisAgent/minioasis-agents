using Minioasis.Application.Notices.Models;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Reservations.UseCases;
using Minioasis.Application.Returns.Models;
using Minioasis.Application.Returns.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Reservations.TestDoubles;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Minioasis.Application.Titles.Models;
using Xunit;

namespace Minioasis.Application.Tests.Reservations.UseCases;

public sealed class SetAsideCopyUseCaseTests
{
    private static readonly ReturnPatron Mei = new(ReservationRecords.Patron(42), "1043", "Mei Ling", "Tan");

    [Fact]
    public async Task Rule_023_11_sets_a_copy_on_the_shelf_aside_and_returns_the_trimmed_barcode_and_the_patron()
    {
        var gateway = Gateway(ReservationRecords.Copy(1012, checkedOut: false), SetAsideCopyGatewayResult.SetAsideFor(Mei));
        var shelf = Shelf(ReservationRecords.Reservation(30, patronId: 42));

        var result = await ExecuteAsync(gateway, shelf, "  MO-1012 ");

        Assert.Equal(new SetAsideCopyResponse("MO-1012", new ReturnPersonResponse("42", "1043", "Mei Ling Tan")), result.Value);
        Assert.Equal(["MO-1012"], gateway.Finds);
        Assert.Equal(["reservations 977"], shelf.Calls);
        Assert.Equal(["MO-1012"], gateway.Writes);
    }

    [Fact]
    public async Task Rule_023_11_a_set_aside_without_a_patron_in_koha_answer_has_a_null_patron()
    {
        var gateway = Gateway(ReservationRecords.Copy(1012, checkedOut: false), SetAsideCopyGatewayResult.SetAsideFor(null));

        var result = await ExecuteAsync(gateway, Shelf(ReservationRecords.Reservation(30)), "MO-1012");

        Assert.Equal(new SetAsideCopyResponse("MO-1012", null), result.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("123456789012345678901234567890123")]
    public async Task Rule_023_11_an_empty_or_too_long_barcode_is_refused_without_calling_koha(string barcode)
    {
        var gateway = Gateway(ReservationRecords.Copy(1012, checkedOut: false), SetAsideCopyGatewayResult.NotSetAside);

        var result = await ExecuteAsync(gateway, Shelf(), barcode);

        Assert.Equal("reservations.invalid_barcode", result.Error!.Definition.Code);
        Assert.Empty(gateway.Finds);
    }

    [Fact]
    public async Task A_body_without_a_barcode_is_an_invalid_request_without_calling_koha()
    {
        var gateway = Gateway(ReservationRecords.Copy(1012, checkedOut: false), SetAsideCopyGatewayResult.NotSetAside);

        var result = await ExecuteAsync(gateway, Shelf(), null);

        Assert.Equal("invalid_request", result.Error!.Definition.Code);
        Assert.Empty(gateway.Finds);
    }

    [Fact]
    public async Task Rule_023_11_a_barcode_that_no_copy_has_is_copy_not_found_with_the_barcode()
    {
        var gateway = new FakeSetAsideCopyGateway(null, SetAsideCopyGatewayResult.NotSetAside);
        var shelf = Shelf();

        var result = await ExecuteAsync(gateway, shelf, " MO-9 ");

        Assert.Equal("reservations.copy_not_found", result.Error!.Definition.Code);
        Assert.Equal("MO-9", result.Error.Metadata["barcode"]);
        Assert.Empty(shelf.Calls);
        Assert.Empty(gateway.Writes);
    }

    public static TheoryData<string, TitleCopy, StoredReservation[]> NotSetAsideCases => new()
    {
        { "on loan", ReservationRecords.Copy(1012, checkedOut: true), [ReservationRecords.Reservation(30)] },
        { "lost", ReservationRecords.Copy(1012, lost: 1, checkedOut: false), [ReservationRecords.Reservation(30)] },
        { "withdrawn", ReservationRecords.Copy(1012, withdrawn: 1, checkedOut: false), [ReservationRecords.Reservation(30)] },
        { "not for loan", ReservationRecords.Copy(1012, notForLoan: 1, checkedOut: false), [ReservationRecords.Reservation(30)] },
        {
            "already set aside",
            ReservationRecords.Copy(1012, checkedOut: false),
            [ReservationRecords.Reservation(30, status: "W", itemId: 1012), ReservationRecords.Reservation(31, patronId: 7, priority: 1)]
        },
        { "no reservation", ReservationRecords.Copy(1012, checkedOut: false), [] },
        { "only a suspended reservation", ReservationRecords.Copy(1012, checkedOut: false), [ReservationRecords.Reservation(30, suspended: true)] },
        {
            "only a reservation ready for pickup",
            ReservationRecords.Copy(1012, checkedOut: false),
            [ReservationRecords.Reservation(30, status: "W", itemId: 1010)]
        },
    };

    [Theory]
    [MemberData(nameof(NotSetAsideCases))]
    public async Task Rule_023_11_a_copy_that_is_not_on_the_shelf_or_a_title_without_a_reservation_in_the_queue_is_refused_without_a_write(
        string because,
        TitleCopy copy,
        StoredReservation[] reservations)
    {
        var gateway = Gateway(copy, SetAsideCopyGatewayResult.SetAsideFor(Mei));

        var result = await ExecuteAsync(gateway, Shelf(reservations), "MO-1012");

        Assert.True(result.Error?.Definition.Code == "reservations.cannot_set_aside", because);
        Assert.Equal("MO-1012", result.Error!.Metadata["barcode"]);
        Assert.Empty(gateway.Writes);
    }

    [Fact]
    public async Task Rule_023_11_a_check_in_that_koha_refuses_or_that_finds_no_reservation_is_cannot_set_aside()
    {
        var gateway = Gateway(ReservationRecords.Copy(1012, checkedOut: false), SetAsideCopyGatewayResult.NotSetAside);

        var result = await ExecuteAsync(gateway, Shelf(ReservationRecords.Reservation(30)), "MO-1012");

        Assert.Equal("reservations.cannot_set_aside", result.Error!.Definition.Code);
        Assert.Equal("MO-1012", result.Error.Metadata["barcode"]);
        Assert.Single(gateway.Writes);
    }

    [Fact]
    public async Task Rule_023_9_a_failure_of_koha_in_the_read_of_reservations_writes_nothing()
    {
        var failure = new KohaFailedException(KohaErrorDefinitions.Unavailable, "Koha timed out.");
        var gateway = Gateway(ReservationRecords.Copy(1012, checkedOut: false), SetAsideCopyGatewayResult.SetAsideFor(Mei));

        var thrown = await Assert.ThrowsAsync<KohaFailedException>(
            () => ExecuteAsync(gateway, new FakeTitleShelfGateway { Failure = failure }, "MO-1012"));

        Assert.Same(failure, thrown);
        Assert.Empty(gateway.Writes);
    }

    [Fact]
    public async Task Brief_038_step_13_the_reader_is_told_and_the_places_behind_the_readers_reservation_move_up()
    {
        var gateway = Gateway(ReservationRecords.Copy(1012, checkedOut: false), SetAsideCopyGatewayResult.SetAsideFor(Mei));
        var shelf = Shelf(
            ReservationRecords.Reservation(29, patronId: 7, priority: 1, suspended: true),
            ReservationRecords.Reservation(30, patronId: 42, priority: 2),
            ReservationRecords.Reservation(31, patronId: 8, priority: 3));
        var notices = new RecordingPatronNoticeGateway();

        await ExecuteAsync(gateway, shelf, "MO-1012", notices);

        var title = TitleId.TryCreate(977, out var titleId) ? titleId : throw new InvalidOperationException();
        Assert.Equal(
            [
                new PatronNotice.ReadyForCollection(ReservationRecords.Patron(42), "1043", title, Title: null, LastDay: null),
                new PatronNotice.QueueMoved(title, Title: null, FromPlace: 2, ToPlace: null),
            ],
            Assert.Single(notices.Actions));
    }

    [Fact]
    public async Task Brief_038_step_13_a_copy_that_was_not_set_aside_sends_no_notice()
    {
        var gateway = Gateway(ReservationRecords.Copy(1012, checkedOut: false), SetAsideCopyGatewayResult.NotSetAside);
        var notices = new RecordingPatronNoticeGateway();

        await ExecuteAsync(gateway, Shelf(ReservationRecords.Reservation(30)), "MO-1012", notices);

        Assert.Empty(notices.Actions);
    }

    private static FakeSetAsideCopyGateway Gateway(TitleCopy copy, SetAsideCopyGatewayResult result) =>
        new(new CopyOfTitle(TitleId.TryCreate(977, out var titleId) ? titleId : throw new InvalidOperationException(), copy), result);

    private static FakeTitleShelfGateway Shelf(params StoredReservation[] reservations)
    {
        var shelf = new FakeTitleShelfGateway();
        shelf.Reservations[977] = reservations;
        return shelf;
    }

    private static Task<ApplicationResult<SetAsideCopyResponse>> ExecuteAsync(
        FakeSetAsideCopyGateway gateway,
        FakeTitleShelfGateway shelf,
        string? barcode,
        RecordingPatronNoticeGateway? notices = null) =>
        new SetAsideCopyUseCase(gateway, shelf, notices ?? new RecordingPatronNoticeGateway())
            .ExecuteAsync(new SetAsideCopyRequest(barcode), TestContext.Current.CancellationToken);
}
