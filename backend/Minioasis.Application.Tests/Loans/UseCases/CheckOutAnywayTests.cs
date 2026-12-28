using Minioasis.Application.Loans.Errors;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Notices.Models;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Loans.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Minioasis.Application.Tests.Reservations.TestDoubles;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Minioasis.Application.Titles.Models;
using System.Globalization;
using Xunit;

namespace Minioasis.Application.Tests.Loans.UseCases;

/// <summary>
/// <see cref="CheckOutBookUseCase"/> with <c>checkOutAnyway</c> true (brief 045, part 3, rules 2 to 5, and part 5).
/// </summary>
public sealed class CheckOutAnywayTests
{
    private const string FindCopy = "find MO-0001";
    private const string Availability = "availability 42 232";
    private const string PutBack = "put back 7";
    private const string CheckOutWithoutToken = "check out 42 232 without a token";

    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-08T16:21:47Z", CultureInfo.InvariantCulture);

    private static readonly GetPatronResponse Patron = LoanRecords.Patron();

    private static readonly CheckOutAvailabilityGatewayResult Available = CheckOutAvailabilityGatewayResult.Available();

    private static readonly CheckOutAvailabilityGatewayResult SetAside = CheckOutAvailabilityGatewayResult.SetAsideForAnother(Reservation(7));

    [Fact]
    public async Task Rule_2_with_no_reason_checks_out_without_a_token_and_returns_the_loan()
    {
        var koha = new FakeCheckOutAnywayGateway(Available);

        var result = await ExecuteAsync(koha, " MO-0001 ");

        Assert.True(result.IsSuccess);
        Assert.Equal("232", result.Value.ItemId);
        Assert.Equal(new DateOnly(2026, 12, 23), result.Value.DueDate);
        Assert.Equal([FindCopy, Availability, CheckOutWithoutToken], koha.Calls);
    }

    [Fact]
    public async Task Rule_4_a_reservation_in_the_queue_is_overridden_with_the_token_of_the_answer()
    {
        var koha = new FakeCheckOutAnywayGateway(CheckOutAvailabilityGatewayResult.ReservedForAnother("token-1"));

        var result = await ExecuteAsync(koha);

        Assert.True(result.IsSuccess);
        Assert.Equal([FindCopy, Availability, "check out 42 232 token-1"], koha.Calls);
    }

    [Theory]
    [InlineData(CheckOutBookOutcome.AlreadyOnLoan, "loans.already_on_loan")]
    [InlineData(CheckOutBookOutcome.PatronExpired, "loans.patron_expired")]
    [InlineData(CheckOutBookOutcome.PatronBlocked, "loans.patron_blocked")]
    [InlineData(CheckOutBookOutcome.PatronOwes, "loans.patron_owes")]
    [InlineData(CheckOutBookOutcome.TooMany, "loans.too_many")]
    [InlineData(CheckOutBookOutcome.OnLoanToAnother, "loans.on_loan_to_another")]
    [InlineData(CheckOutBookOutcome.Reserved, "loans.reserved")]
    [InlineData(CheckOutBookOutcome.NotForLoan, "loans.not_for_loan")]
    public async Task Rule_2_another_reason_refuses_with_its_row_and_writes_nothing(CheckOutBookOutcome outcome, string code)
    {
        var koha = new FakeCheckOutAnywayGateway(CheckOutAvailabilityGatewayResult.Blocked(CheckOutBookGatewayResult.Failed(outcome)));

        var result = await ExecuteAsync(koha);

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal([FindCopy, Availability], koha.Calls);
    }

    [Fact]
    public async Task Rule_2_a_reason_of_no_row_refuses_with_kohas_codes()
    {
        var koha = new FakeCheckOutAnywayGateway(
            CheckOutAvailabilityGatewayResult.Blocked(CheckOutBookGatewayResult.Refused(["AGE_RESTRICTION", "PREVISSUE"])));

        var result = await ExecuteAsync(koha);

        Assert.Same(LoanErrorDefinitions.Refused, result.Error!.Definition);
        Assert.Equal("AGE_RESTRICTION, PREVISSUE", result.Error.Metadata["reasons"]);
        Assert.Equal([FindCopy, Availability], koha.Calls);
    }

    [Fact]
    public async Task Brief_007_rule_3_an_unknown_barcode_is_not_found_and_nothing_else_is_asked()
    {
        var koha = new FakeCheckOutAnywayGateway { Copy = null };

        var result = await ExecuteAsync(koha);

        Assert.Same(LoanErrorDefinitions.ItemNotFound, result.Error!.Definition);
        Assert.Equal("MO-0001", result.Error.Metadata["barcode"]);
        Assert.Equal([FindCopy], koha.Calls);
    }

    [Fact]
    public async Task Rule_3_a_copy_set_aside_is_put_back_in_the_queue_and_checked_out_with_the_token_of_the_second_answer()
    {
        var koha = new FakeCheckOutAnywayGateway(SetAside, CheckOutAvailabilityGatewayResult.ReservedForAnother("token-2"));

        var result = await ExecuteAsync(koha);

        Assert.True(result.IsSuccess);
        Assert.Equal([FindCopy, Availability, PutBack, Availability, "check out 42 232 token-2"], koha.Calls);
    }

    [Fact]
    public async Task Rule_3_when_no_reservation_remains_after_the_put_back_the_book_is_checked_out_without_a_token()
    {
        var koha = new FakeCheckOutAnywayGateway(SetAside, Available);

        var result = await ExecuteAsync(koha);

        Assert.True(result.IsSuccess);
        Assert.Equal([FindCopy, Availability, PutBack, Availability, CheckOutWithoutToken], koha.Calls);
    }

    [Fact]
    public async Task Rule_3_another_reason_in_the_second_answer_refuses_without_a_loan()
    {
        var koha = new FakeCheckOutAnywayGateway(
            SetAside,
            CheckOutAvailabilityGatewayResult.Blocked(CheckOutBookGatewayResult.Failed(CheckOutBookOutcome.TooMany)));

        var result = await ExecuteAsync(koha);

        Assert.Same(LoanErrorDefinitions.TooMany, result.Error!.Definition);
        Assert.Equal([FindCopy, Availability, PutBack, Availability], koha.Calls);
    }

    [Fact]
    public async Task Rule_3_a_copy_still_set_aside_after_the_one_put_back_is_reserved_and_nothing_is_checked_out()
    {
        var koha = new FakeCheckOutAnywayGateway(SetAside, CheckOutAvailabilityGatewayResult.SetAsideForAnother(Reservation(8)));

        var result = await ExecuteAsync(koha);

        Assert.Same(LoanErrorDefinitions.Reserved, result.Error!.Definition);
        Assert.Empty(result.Error.Metadata);
        Assert.Equal([FindCopy, Availability, PutBack, Availability], koha.Calls);
    }

    [Fact]
    public async Task Rule_5_a_reservation_that_no_longer_exists_reads_the_availability_again()
    {
        var koha = new FakeCheckOutAnywayGateway(SetAside, Available) { ReservationExists = false };

        var result = await ExecuteAsync(koha);

        Assert.True(result.IsSuccess);
        Assert.Equal([FindCopy, Availability, PutBack, Availability, CheckOutWithoutToken], koha.Calls);
    }

    [Fact]
    public async Task Rule_5_a_refusal_of_the_check_out_is_refused_as_brief_007_rule_6_says()
    {
        var koha = new FakeCheckOutAnywayGateway(CheckOutAvailabilityGatewayResult.ReservedForAnother("token-1"))
        {
            CheckOut = CheckOutBookGatewayResult.Refused([]),
        };

        var result = await ExecuteAsync(koha);

        Assert.Same(LoanErrorDefinitions.Refused, result.Error!.Definition);
        Assert.Empty(result.Error.Metadata);
    }

    [Theory]
    [InlineData("find", 1)]
    [InlineData("availability", 1)]
    public async Task Part_5_a_failure_of_koha_before_the_put_back_writes_nothing(string step, int occurrence)
    {
        var koha = new FakeCheckOutAnywayGateway(SetAside, Available);
        koha.Failures[(step, occurrence)] = KohaFailure.Unavailable();

        await Assert.ThrowsAsync<KohaFailedException>(() => ExecuteAsync(koha));

        Assert.DoesNotContain(koha.Calls, call => call.StartsWith("put back", StringComparison.Ordinal) || call.StartsWith("check out", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("put back", 1)]
    [InlineData("availability", 2)]
    [InlineData("check out", 1)]
    public async Task Part_5_a_failure_of_koha_after_the_put_back_fails_the_request_and_repeats_no_write(string step, int occurrence)
    {
        var koha = new FakeCheckOutAnywayGateway(SetAside, CheckOutAvailabilityGatewayResult.ReservedForAnother("token-2"));
        koha.Failures[(step, occurrence)] = KohaFailure.Unavailable();

        await Assert.ThrowsAsync<KohaFailedException>(() => ExecuteAsync(koha));

        Assert.Single(koha.Calls, call => call.StartsWith("put back", StringComparison.Ordinal));
        Assert.True(koha.Calls.Count(call => call.StartsWith("check out", StringComparison.Ordinal)) <= 1);
    }

    [Fact]
    public async Task The_patron_is_read_and_brief_030_rule_3_applies_before_the_reservation_is_touched()
    {
        var koha = new FakeCheckOutAnywayGateway(SetAside, Available);

        var missing = await ExecuteAsync(koha, patrons: new FakeGetPatronGateway((GetPatronResponse?)null));
        var owes = await ExecuteAsync(koha, standing: PatronStandings.Of(50m, 50));

        Assert.Same(PatronErrorDefinitions.NotFound, missing.Error!.Definition);
        Assert.Same(PatronErrorDefinitions.OwesDeposit, owes.Error!.Definition);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task An_invalid_barcode_is_refused_without_calling_koha()
    {
        var koha = new FakeCheckOutAnywayGateway(Available);

        var result = await ExecuteAsync(koha, "   ");

        Assert.Same(LoanErrorDefinitions.InvalidBarcode, result.Error!.Definition);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Brief_038_rule_7_a_book_taken_from_another_patron_puts_that_patron_back_as_number_1_and_moves_the_queue_down()
    {
        var koha = new FakeCheckOutAnywayGateway(SetAside, CheckOutAvailabilityGatewayResult.ReservedForAnother("token-2"));
        var notices = new RecordingPatronNoticeGateway();

        await ExecuteAsync(koha, notices: notices);

        var title = TitleId.TryCreate(1232, out var titleId) ? titleId : throw new InvalidOperationException();
        Assert.Equal(
            [
                new PatronNotice.CheckedOut(ReservationRecords.Patron(42), "1043", "The Little Prince", new DateOnly(2026, 12, 23)),
                new PatronNotice.NoLongerReady(Reservation(7), title, "The Little Prince"),
                new PatronNotice.QueueMoved(title, "The Little Prince", FromPlace: 2, ToPlace: null),
            ],
            Assert.Single(notices.Actions));
    }

    [Fact]
    public async Task Brief_038_rule_7_with_the_borrowers_own_reservation_filled_only_the_places_ahead_of_it_move_down()
    {
        var koha = new FakeCheckOutAnywayGateway(SetAside, CheckOutAvailabilityGatewayResult.ReservedForAnother("token-2"));
        var reservations = new FakeListPatronReservationsGateway([ReservationRecords.Reservation(5, priority: 3, titleId: 1232)]);
        var notices = new RecordingPatronNoticeGateway();

        await ExecuteAsync(koha, reservations: reservations, notices: notices);

        var moved = Assert.IsType<PatronNotice.QueueMoved>(notices.Notices[^1]);
        Assert.Equal((2, (int?)3), (moved.FromPlace, moved.ToPlace));
    }

    [Fact]
    public async Task Brief_038_step_13_a_reservation_that_no_longer_existed_is_not_announced()
    {
        var koha = new FakeCheckOutAnywayGateway(SetAside, Available) { ReservationExists = false };
        var notices = new RecordingPatronNoticeGateway();

        await ExecuteAsync(koha, notices: notices);

        Assert.IsType<PatronNotice.CheckedOut>(Assert.Single(notices.Notices));
    }

    private static ReservationId Reservation(int value) =>
        ReservationId.TryCreate(value, out var reservationId) ? reservationId : throw new ArgumentOutOfRangeException(nameof(value));

    private static Task<ApplicationResult<LoanResponse>> ExecuteAsync(
        FakeCheckOutAnywayGateway anyway,
        string barcode = "MO-0001",
        FakeGetPatronGateway? patrons = null,
        PatronStanding? standing = null,
        FakeListPatronReservationsGateway? reservations = null,
        RecordingPatronNoticeGateway? notices = null)
    {
        var checkOut = new FakeCheckOutBookGateway(CheckOutBookGatewayResult.Failed(CheckOutBookOutcome.Reserved));
        return new CheckOutBookUseCase(
                patrons ?? new FakeGetPatronGateway(Patron),
                standing ?? PatronStandings.Of(),
                checkOut,
                anyway,
                new FakeTitleShelfGateway(),
                reservations ?? new FakeListPatronReservationsGateway([]),
                notices ?? new RecordingPatronNoticeGateway(),
                LostBookCharges.Of(),
                new FixedTimeProvider(Now))
            .ExecuteAsync(new CheckOutBookRequest("42", barcode, CheckOutAnyway: true), TestContext.Current.CancellationToken);
    }
}
