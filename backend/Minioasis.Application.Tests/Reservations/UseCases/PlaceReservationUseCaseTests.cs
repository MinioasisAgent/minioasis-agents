using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Reservations.Errors;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Reservations.Outcomes;
using Minioasis.Application.Reservations.Requests;
using Minioasis.Application.Reservations.Responses;
using Minioasis.Application.Reservations.Results;
using Minioasis.Application.Reservations.UseCases;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Fines.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Minioasis.Application.Tests.Reservations.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Reservations.UseCases;

public sealed class PlaceReservationUseCaseTests
{
    private static readonly GetPatronResponse Patron = PatronRecord(expired: false);

    /// <summary>One copy that can be lent and is on loan, so the title can be reserved.</summary>
    private static readonly ListTitleCopiesGatewayResult OneCopyOnLoan =
        ListTitleCopiesGatewayResult.Listed("The Little Prince", [ReservationRecords.Copy(1010)]);

    private static readonly PlaceReservationGatewayResult Placed = PlaceReservationGatewayResult.Placed(
        ReservationRecords.Reservation(36, priority: 2) with
        {
            Title = null
        });

    [Fact]
    public async Task Places_the_reservation_and_returns_it_with_the_title_of_the_copies_and_its_place_in_the_queue()
    {
        var patrons = new FakeGetPatronGateway(GetPatronGatewayResult.Found(Patron));
        var gateway = Gateway(reservations: [ReservationRecords.Reservation(30, patronId: 7)]);

        var result = await ExecuteAsync(patrons, gateway, "42", "977");

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new PatronReservationResponse("36", "977", "The Little Prince", new DateOnly(2026, 12, 10), "queued", 2, null, null),
            result.Value);
        Assert.Equal(42, patrons.LastPatronId!.Value);
        Assert.Equal(42, gateway.LastPatronId!.Value);
        Assert.Equal(977, gateway.LastTitleId!.Value);
        Assert.Equal(1, gateway.Writes);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("01")]
    [InlineData("abc")]
    public async Task Rule_023_1_refuses_an_invalid_patron_id_without_calling_koha(string id)
    {
        var patrons = new FakeGetPatronGateway(GetPatronGatewayResult.Found(Patron));
        var gateway = Gateway();

        var result = await ExecuteAsync(patrons, gateway, id, "977");

        Assert.Equal("patrons.invalid_identifier", result.Error!.Definition.Code);
        Assert.Equal("reservations.place", result.Error.Operation);
        AssertNoCall(patrons, gateway);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("1.5")]
    [InlineData("2147483648")]
    [InlineData("")]
    public async Task Rule_023_1_refuses_an_invalid_title_id_without_calling_koha(string titleId)
    {
        var patrons = new FakeGetPatronGateway(GetPatronGatewayResult.Found(Patron));
        var gateway = Gateway();

        var result = await ExecuteAsync(patrons, gateway, "42", titleId);

        Assert.Equal("reservations.invalid_identifier", result.Error!.Definition.Code);
        AssertNoCall(patrons, gateway);
    }

    [Fact]
    public async Task Refuses_a_body_without_a_title_id_without_calling_koha()
    {
        var patrons = new FakeGetPatronGateway(GetPatronGatewayResult.Found(Patron));
        var gateway = Gateway();

        var result = await ExecuteAsync(patrons, gateway, "42", null);

        Assert.Equal("reservations.invalid_request", result.Error!.Definition.Code);
        AssertNoCall(patrons, gateway);
    }

    [Fact]
    public async Task Rule_023_2_a_patron_that_koha_does_not_have_is_not_found_with_its_number()
    {
        var gateway = Gateway();

        var result = await ExecuteAsync(
            new FakeGetPatronGateway(GetPatronGatewayResult.Failed(GetPatronOutcome.NotFound)), gateway, "77", "977");

        Assert.Equal("patrons.not_found", result.Error!.Definition.Code);
        Assert.Equal("77", result.Error.Metadata["id"]);
        Assert.Equal(0, gateway.CopyReads);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Rule_023_2_an_expired_patron_cannot_reserve_and_nothing_is_written()
    {
        var gateway = Gateway();

        var result = await ExecuteAsync(
            new FakeGetPatronGateway(GetPatronGatewayResult.Found(PatronRecord(expired: true))), gateway, "42", "977");

        Assert.Equal("reservations.patron_expired", result.Error!.Definition.Code);
        Assert.Equal(0, gateway.CopyReads);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Rule_023_3_a_title_that_koha_does_not_have_is_title_not_found()
    {
        var gateway = Gateway(copies: ListTitleCopiesGatewayResult.Failed(ListTitleCopiesOutcome.TitleNotFound));

        var result = await ExecuteAsync(gateway, "977");

        Assert.Equal("reservations.title_not_found", result.Error!.Definition.Code);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Rule_023_3_a_title_whose_copies_are_lost_withdrawn_or_not_for_loan_has_no_copies()
    {
        var gateway = Gateway(copies: ListTitleCopiesGatewayResult.Listed(
            "The Little Prince",
            [
                ReservationRecords.Copy(1, lost: 1, checkedOut: false),
                ReservationRecords.Copy(2, withdrawn: 1, checkedOut: false),
                ReservationRecords.Copy(3, notForLoan: -1, checkedOut: false),
            ]));

        var result = await ExecuteAsync(gateway, "977");

        Assert.Equal("reservations.no_copies", result.Error!.Definition.Code);
        Assert.Equal(0, gateway.ReservationReads);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Rule_023_3_a_title_without_any_copy_has_no_copies()
    {
        var gateway = Gateway(copies: ListTitleCopiesGatewayResult.Listed(null, []));

        var result = await ExecuteAsync(gateway, "977");

        Assert.Equal("reservations.no_copies", result.Error!.Definition.Code);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Rule_023_4_a_copy_on_the_shelf_refuses_the_reservation_and_nothing_is_written()
    {
        // 1010 is on loan and 1011 is lost, so only 1012 decides: it can be lent and is not on loan.
        var gateway = Gateway(copies: ListTitleCopiesGatewayResult.Listed(
            "The Little Prince",
            [
                ReservationRecords.Copy(1010),
                ReservationRecords.Copy(1011, lost: 1, checkedOut: false),
                ReservationRecords.Copy(1012, checkedOut: false),
            ]));

        var result = await ExecuteAsync(gateway, "977");

        Assert.Equal("reservations.copy_on_shelf", result.Error!.Definition.Code);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Rule_023_4_a_copy_that_a_current_reservation_names_is_not_on_the_shelf()
    {
        // 1012 is not on loan, but it is set aside for patron 7, so the title can be reserved.
        var gateway = Gateway(
            copies: ListTitleCopiesGatewayResult.Listed(
                "The Little Prince",
                [ReservationRecords.Copy(1010), ReservationRecords.Copy(1012, checkedOut: false)]),
            reservations: [ReservationRecords.Reservation(30, patronId: 7, status: "W", itemId: 1012)]);

        var result = await ExecuteAsync(gateway, "977");

        Assert.True(result.IsSuccess);
        Assert.Equal(1, gateway.Writes);
    }

    [Fact]
    public async Task Rule_023_4_a_lost_copy_that_is_not_on_loan_is_not_on_the_shelf()
    {
        var gateway = Gateway(copies: ListTitleCopiesGatewayResult.Listed(
            "The Little Prince",
            [ReservationRecords.Copy(1010), ReservationRecords.Copy(1011, lost: 2, checkedOut: false)]));

        var result = await ExecuteAsync(gateway, "977");

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Rule_023_4_a_patron_who_already_reserved_the_title_is_refused_and_nothing_is_written()
    {
        var gateway = Gateway(reservations:
        [
            ReservationRecords.Reservation(30, patronId: 7),
            ReservationRecords.Reservation(31, patronId: 42, priority: 2),
        ]);

        var result = await ExecuteAsync(gateway, "977");

        Assert.Equal("reservations.already_reserved", result.Error!.Definition.Code);
        Assert.Equal(0, gateway.Writes);
    }

    [Theory]
    [InlineData(PlaceReservationOutcome.PatronExpired, "reservations.patron_expired")]
    [InlineData(PlaceReservationOutcome.LimitReached, "reservations.limit_reached")]
    [InlineData(PlaceReservationOutcome.AlreadyReserved, "reservations.already_reserved")]
    [InlineData(PlaceReservationOutcome.PatronOwes, "reservations.patron_owes")]
    [InlineData(PlaceReservationOutcome.PatronBlocked, "reservations.patron_blocked")]
    [InlineData(PlaceReservationOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(PlaceReservationOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(PlaceReservationOutcome.Unavailable, "koha.unavailable")]
    public async Task Rules_023_6_and_9_each_answer_of_kohas_write_gives_its_error(PlaceReservationOutcome outcome, string code)
    {
        var gateway = Gateway(placed: PlaceReservationGatewayResult.Failed(outcome));

        var result = await ExecuteAsync(gateway, "977");

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("reservations.place", result.Error.Operation);
        Assert.Equal(1, gateway.Writes);
    }

    [Fact]
    public async Task Rule_023_6_a_refusal_for_another_reason_carries_kohas_code_as_the_reason()
    {
        var gateway = Gateway(placed: PlaceReservationGatewayResult.Refused("ageRestricted"));

        var result = await ExecuteAsync(gateway, "977");

        Assert.Equal("reservations.refused", result.Error!.Definition.Code);
        Assert.Equal("ageRestricted", result.Error.Metadata["reason"]);
    }

    [Theory]
    [InlineData(GetPatronOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(GetPatronOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(GetPatronOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_023_9_a_failed_read_of_the_patron_writes_nothing(GetPatronOutcome outcome, string code)
    {
        var gateway = Gateway();

        var result = await ExecuteAsync(new FakeGetPatronGateway(GetPatronGatewayResult.Failed(outcome)), gateway, "42", "977");

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal(0, gateway.Writes);
    }

    [Theory]
    [InlineData(ListTitleCopiesOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListTitleCopiesOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListTitleCopiesOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_023_9_a_failed_read_of_the_copies_writes_nothing(ListTitleCopiesOutcome outcome, string code)
    {
        var gateway = Gateway(copies: ListTitleCopiesGatewayResult.Failed(outcome));

        var result = await ExecuteAsync(gateway, "977");

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal(0, gateway.Writes);
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_023_9_a_failed_read_of_the_titles_reservations_writes_nothing(ListOutcome outcome, string code)
    {
        var gateway = new FakePlaceReservationGateway(OneCopyOnLoan, ListGatewayResult<StoredReservation>.Failed(outcome), Placed);

        var result = await ExecuteAsync(gateway, "977");

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Rule_030_3_refuses_a_terminated_patron_before_any_other_read_or_write()
    {
        var gateway = Gateway();
        var terminated = PatronRecord(expired: true) with
        {
            Termination = new PatronTermination(null, null)
        };

        var result = await ExecuteAsync(new FakeGetPatronGateway(GetPatronGatewayResult.Found(terminated)), gateway, "42", "977");

        Assert.Same(PatronErrorDefinitions.Terminated, result.Error!.Definition);
        Assert.Equal(0, gateway.CopyReads);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Rule_030_3_refuses_a_patron_who_owes_the_deposit_before_any_other_read_or_write()
    {
        var gateway = Gateway();

        var result = await ExecuteAsync(
            new FakeGetPatronGateway(GetPatronGatewayResult.Found(PatronRecord(expired: false))),
            gateway,
            "42",
            "977",
            PatronStandings.Of(50m, 50));

        Assert.Same(PatronErrorDefinitions.OwesDeposit, result.Error!.Definition);
        Assert.Equal(0, gateway.CopyReads);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Rule_036_3_refuses_a_patron_whose_balance_and_late_books_reach_the_deposit_before_any_other_read_or_write()
    {
        var gateway = Gateway();

        var result = await ExecuteAsync(
            new FakeGetPatronGateway(GetPatronGatewayResult.Found(PatronRecord(expired: false))),
            gateway,
            "42",
            "977",
            PatronStandings.Of(45m, 50, lateFines: LateFinesReaders.WithLoans(null, LateFinesReaders.LoanDue("2026-12-02"))));

        Assert.Same(PatronErrorDefinitions.LateBooksReachDeposit, result.Error!.Definition);
        Assert.Equal(("45.00", "5.00", "50.00"), (result.Error.Metadata["owed"], result.Error.Metadata["late"], result.Error.Metadata["deposit"]));
        Assert.Equal(0, gateway.CopyReads);
        Assert.Equal(0, gateway.Writes);
    }

    [Fact]
    public async Task Rule_030_3_an_expired_membership_keeps_its_own_refusal_when_the_patron_also_owes()
    {
        var result = await ExecuteAsync(
            new FakeGetPatronGateway(GetPatronGatewayResult.Found(PatronRecord(expired: true))),
            Gateway(),
            "42",
            "977",
            PatronStandings.Of(80m, 50));

        Assert.Same(ReservationErrorDefinitions.PatronExpired, result.Error!.Definition);
    }

    private static GetPatronResponse PatronRecord(bool expired) => new(
        "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2027-12-04", "M3", PatronGender.Female,
        "900101011234", "012", null, null, null, null, null, null, null, null, Expired: expired);

    private static FakePlaceReservationGateway Gateway(
        ListTitleCopiesGatewayResult? copies = null,
        IReadOnlyList<StoredReservation>? reservations = null,
        PlaceReservationGatewayResult? placed = null) =>
        new(copies ?? OneCopyOnLoan, ListGatewayResult<StoredReservation>.Listed(reservations ?? []), placed ?? Placed);

    private static void AssertNoCall(FakeGetPatronGateway patrons, FakePlaceReservationGateway gateway)
    {
        Assert.Equal(0, patrons.Calls);
        Assert.Equal(0, gateway.CopyReads);
        Assert.Equal(0, gateway.ReservationReads);
        Assert.Equal(0, gateway.Writes);
    }

    private static Task<ApplicationResult<PatronReservationResponse>> ExecuteAsync(FakePlaceReservationGateway gateway, string titleId) =>
        ExecuteAsync(new FakeGetPatronGateway(GetPatronGatewayResult.Found(Patron)), gateway, "42", titleId);

    private static Task<ApplicationResult<PatronReservationResponse>> ExecuteAsync(
        FakeGetPatronGateway patrons,
        FakePlaceReservationGateway gateway,
        string patronId,
        string? titleId,
        PatronStanding? standing = null) =>
        new PlaceReservationUseCase(patrons, standing ?? PatronStandings.Of(), gateway)
            .ExecuteAsync(new PlaceReservationRequest(patronId, titleId), TestContext.Current.CancellationToken);
}
