using Minioasis.Application.Loans.Errors;
using Minioasis.Application.Loans.Outcomes;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Notices.Models;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Reservations.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Fines.TestDoubles;
using Minioasis.Application.Tests.Loans.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Minioasis.Application.Tests.Reservations.TestDoubles;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Minioasis.Application.Titles.Models;
using System.Globalization;
using Xunit;

namespace Minioasis.Application.Tests.Loans.UseCases;

public sealed class CheckOutBookUseCaseTests
{
    /// <summary>The moment of the loan on the test Koha in brief 007, part 3, rule 7: 2026-12-08 in UTC.</summary>
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-08T16:21:47Z", CultureInfo.InvariantCulture);

    private static readonly GetPatronResponse Patron = new(
        "42", "1043", "Mei Ling", "Tan", null, "2026-12-04", "2027-12-04", "M3", PatronGender.Female,
        "900101011234", "012", null, null, null, null, null, null, null, null, Expired: false);

    private static readonly CheckOutBookGatewayResult CheckedOut = CheckOutBookGatewayResult.CheckedOut(
        LoanRecords.Loan(232, "2026-12-09T00:21:46+08:00", "2026-12-23T23:59:00+08:00"));

    [Fact]
    public async Task Checks_out_the_book_and_returns_the_loan_with_the_dates_of_kohas_time_zone()
    {
        var patrons = new FakeGetPatronGateway(Patron);
        var checkOut = new FakeCheckOutBookGateway(CheckedOut);

        var result = await ExecuteAsync(patrons, checkOut, new CheckOutBookRequest("42", "  MO-0001\t"));

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new LoanResponse("232", "1232", "MO-0001", "The Little Prince", DateTimeOffset.Parse("2026-12-09T00:21:46+08:00", CultureInfo.InvariantCulture), new DateOnly(2026, 12, 23), Overdue: false, Renewals: 0, Lost: false, LostCharge: null),
            result.Value);
        Assert.Equal(42, patrons.LastPatronId!.Value);
        Assert.Equal(42, checkOut.LastPatronId!.Value);
        Assert.Equal("MO-0001", checkOut.LastBarcode!.Value);
    }

    [Fact]
    public async Task Brief_039_the_new_loan_carries_the_lost_charge_of_its_copys_price()
    {
        var checkOut = new FakeCheckOutBookGateway(CheckOutBookGatewayResult.CheckedOut(
            LoanRecords.Loan(232, "2026-12-09T00:21:46+08:00", "2026-12-23T23:59:00+08:00", price: 45.9m)));

        var result = await ExecuteAsync(new FakeGetPatronGateway(Patron), checkOut, new CheckOutBookRequest("42", "MO-0001"));

        Assert.Equal(91.8m, result.Value!.LostCharge);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("123456789012345678901234567890123")]
    public async Task Rule_007_1_refuses_an_invalid_barcode_without_calling_koha(string barcode)
    {
        var patrons = new FakeGetPatronGateway(Patron);
        var checkOut = new FakeCheckOutBookGateway(CheckedOut);

        var result = await ExecuteAsync(patrons, checkOut, new CheckOutBookRequest("42", barcode));

        Assert.Same(LoanErrorDefinitions.InvalidBarcode, result.Error!.Definition);
        Assert.Equal((0, 0), (patrons.Calls, checkOut.Calls));
    }

    [Fact]
    public async Task Refuses_a_body_without_a_barcode_string_without_calling_koha()
    {
        var patrons = new FakeGetPatronGateway(Patron);
        var checkOut = new FakeCheckOutBookGateway(CheckedOut);

        var result = await ExecuteAsync(patrons, checkOut, new CheckOutBookRequest("42", Barcode: null));

        Assert.Same(RequestErrorDefinitions.InvalidRequest, result.Error!.Definition);
        Assert.Equal((0, 0), (patrons.Calls, checkOut.Calls));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("01")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    [InlineData("")]
    public async Task Refuses_an_invalid_patron_id_before_the_body_without_calling_koha(string id)
    {
        var patrons = new FakeGetPatronGateway(Patron);
        var checkOut = new FakeCheckOutBookGateway(CheckedOut);

        var result = await ExecuteAsync(patrons, checkOut, new CheckOutBookRequest(id, Barcode: null));

        Assert.Same(PatronErrorDefinitions.InvalidIdentifier, result.Error!.Definition);
        Assert.Equal((0, 0), (patrons.Calls, checkOut.Calls));
    }

    [Fact]
    public async Task Rule_007_2_stops_with_patron_not_found_before_any_loan_request()
    {
        var patrons = new FakeGetPatronGateway((GetPatronResponse?)null);
        var checkOut = new FakeCheckOutBookGateway(CheckedOut);

        var result = await ExecuteAsync(patrons, checkOut, new CheckOutBookRequest("2147483647", "MO-0001"));

        Assert.Same(PatronErrorDefinitions.NotFound, result.Error!.Definition);
        Assert.Equal("2147483647", result.Error.Metadata["id"]);
        Assert.Equal(0, checkOut.Calls);
    }

    [Fact]
    public async Task Reports_an_unknown_barcode_with_the_trimmed_barcode()
    {
        var result = await ExecuteAsync(
            new FakeGetPatronGateway(Patron),
            new FakeCheckOutBookGateway(CheckOutBookGatewayResult.Failed(CheckOutBookOutcome.ItemNotFound)),
            new CheckOutBookRequest("42", " MO-9999 "));

        Assert.Same(LoanErrorDefinitions.ItemNotFound, result.Error!.Definition);
        Assert.Equal("MO-9999", result.Error.Metadata["barcode"]);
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
    public async Task Rule_007_4_and_10_each_outcome_of_the_gateway_gives_its_error(CheckOutBookOutcome outcome, string code)
    {
        var result = await ExecuteAsync(
            new FakeGetPatronGateway(Patron),
            new FakeCheckOutBookGateway(CheckOutBookGatewayResult.Failed(outcome)),
            new CheckOutBookRequest("42", "MO-0001"));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Empty(result.Error.Metadata);
    }

    [Fact]
    public async Task Rule_007_4_a_refusal_for_another_reason_names_kohas_codes_joined_by_a_comma()
    {
        var result = await ExecuteAsync(
            new FakeGetPatronGateway(Patron),
            new FakeCheckOutBookGateway(CheckOutBookGatewayResult.Refused(["AGE_RESTRICTION", "BIBLIO_ALREADY_ISSUED"])),
            new CheckOutBookRequest("42", "MO-0001"));

        Assert.Same(LoanErrorDefinitions.Refused, result.Error!.Definition);
        Assert.Equal("AGE_RESTRICTION, BIBLIO_ALREADY_ISSUED", result.Error.Metadata["reasons"]);
    }

    [Fact]
    public async Task Rule_007_6_a_refusal_without_reasons_leaves_the_reasons_to_the_message()
    {
        var result = await ExecuteAsync(
            new FakeGetPatronGateway(Patron),
            new FakeCheckOutBookGateway(CheckOutBookGatewayResult.Refused([])),
            new CheckOutBookRequest("42", "MO-0001"));

        Assert.Same(LoanErrorDefinitions.Refused, result.Error!.Definition);
        Assert.Empty(result.Error.Metadata);
    }

    [Fact]
    public async Task Rule_030_3_refuses_a_terminated_patron_before_any_write_and_without_reading_the_account()
    {
        var checkOut = new FakeCheckOutBookGateway(CheckedOut);
        var accounts = new FakePatronAccountGateway();
        var terminated = Patron with
        {
            Termination = new PatronTermination(new DateOnly(2027, 2, 1), TerminationReason.RulesBroken)
        };

        var result = await ExecuteAsync(
            new FakeGetPatronGateway(terminated),
            checkOut,
            new CheckOutBookRequest("42", "MO-0001"),
            PatronStandings.Of(accounts: accounts));

        Assert.Same(PatronErrorDefinitions.Terminated, result.Error!.Definition);
        Assert.Equal(0, checkOut.Calls);
        Assert.Empty(accounts.Calls);
    }

    [Theory]
    [InlineData(50, 50)]
    [InlineData(80.5, 50)]
    [InlineData(0.01, 0)]
    public async Task Rule_030_3_refuses_a_patron_who_owes_at_least_the_deposit_before_any_write(decimal balance, int deposit)
    {
        var checkOut = new FakeCheckOutBookGateway(CheckedOut);

        var result = await ExecuteAsync(
            new FakeGetPatronGateway(Patron),
            checkOut,
            new CheckOutBookRequest("42", "MO-0001"),
            PatronStandings.Of(balance, deposit));

        Assert.Same(PatronErrorDefinitions.OwesDeposit, result.Error!.Definition);
        Assert.Equal(
            new Dictionary<string, string>
            {
                ["owed"] = balance.ToString("0.00", CultureInfo.InvariantCulture),
                ["deposit"] = deposit.ToString("0.00", CultureInfo.InvariantCulture),
            },
            result.Error.Metadata);
        Assert.Equal(0, checkOut.Calls);
    }

    [Fact]
    public async Task Rule_030_3_lends_to_a_patron_who_owes_less_than_the_deposit()
    {
        var result = await ExecuteAsync(
            new FakeGetPatronGateway(Patron),
            new FakeCheckOutBookGateway(CheckedOut),
            new CheckOutBookRequest("42", "MO-0001"),
            PatronStandings.Of(49.99m, 50));

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Rule_030_3_leaves_an_expired_membership_to_kohas_refusal_as_before()
    {
        var expired = Patron with
        {
            Expired = true
        };
        var checkOut = new FakeCheckOutBookGateway(CheckOutBookGatewayResult.Failed(CheckOutBookOutcome.PatronExpired));

        var result = await ExecuteAsync(
            new FakeGetPatronGateway(expired),
            checkOut,
            new CheckOutBookRequest("42", "MO-0001"),
            PatronStandings.Of(80m, 50));

        Assert.Same(LoanErrorDefinitions.PatronExpired, result.Error!.Definition);
    }

    [Fact]
    public async Task Rule_030_3_when_the_balance_cannot_be_read_nothing_is_lent()
    {
        var checkOut = new FakeCheckOutBookGateway(CheckedOut);
        var accounts = new FakePatronAccountGateway();
        var standing = PatronStandings.Of(accounts: accounts);
        accounts.Failures["account"] = KohaFailure.Unavailable();

        await Assert.ThrowsAsync<KohaFailedException>(() => ExecuteAsync(
            new FakeGetPatronGateway(Patron),
            checkOut,
            new CheckOutBookRequest("42", "MO-0001"),
            standing));

        Assert.Equal(0, checkOut.Calls);
    }

    [Fact]
    public async Task Rule_045_1_without_check_out_anyway_a_copy_set_aside_for_another_patron_stays_reserved_and_is_never_overridden()
    {
        var checkOut = new FakeCheckOutBookGateway(CheckOutBookGatewayResult.Failed(CheckOutBookOutcome.Reserved));
        var anyway = SetAsideForAnother();
        var shelf = new FakeTitleShelfGateway();

        var result = await ExecuteAsync(new FakeGetPatronGateway(Patron), checkOut, new CheckOutBookRequest("42", "MO-0001", CheckOutAnyway: false), anyway: anyway, shelf: shelf);

        Assert.Same(LoanErrorDefinitions.Reserved, result.Error!.Definition);
        Assert.Equal(1, checkOut.Calls);
        Assert.Equal(["find MO-0001", "availability 42 232"], anyway.Calls);
        Assert.Empty(shelf.Calls);
    }

    [Fact]
    public async Task Brief_038_step_13_the_borrower_is_told_of_the_loan_after_the_reservations_were_read()
    {
        var reservations = new FakeListPatronReservationsGateway([]);
        var notices = new RecordingPatronNoticeGateway();

        var result = await ExecuteAsync(
            new FakeGetPatronGateway(Patron), new FakeCheckOutBookGateway(CheckedOut), new CheckOutBookRequest("42", "MO-0001"),
            reservations: reservations, notices: notices);

        Assert.True(result.IsSuccess);
        Assert.Equal(42, reservations.LastPatronId!.Value);
        var notice = Assert.Single(Assert.Single(notices.Actions));
        Assert.Equal(
            new PatronNotice.CheckedOut(ReservationRecords.Patron(42), "1043", "The Little Prince", new DateOnly(2026, 12, 23)),
            notice);
    }

    [Fact]
    public async Task Brief_038_rule_7_a_check_out_that_fills_the_borrowers_waiting_reservation_moves_the_places_behind_it()
    {
        var reservations = new FakeListPatronReservationsGateway(
        [
            ReservationRecords.Reservation(5, priority: 3, titleId: 1232),
            ReservationRecords.Reservation(6, priority: 1, titleId: 999),
        ]);
        var notices = new RecordingPatronNoticeGateway();

        await ExecuteAsync(
            new FakeGetPatronGateway(Patron), new FakeCheckOutBookGateway(CheckedOut), new CheckOutBookRequest("42", "MO-0001"),
            reservations: reservations, notices: notices);

        Assert.Equal(
            new PatronNotice.QueueMoved(Title(1232), "The Little Prince", FromPlace: 3, ToPlace: null),
            Assert.IsType<PatronNotice.QueueMoved>(Assert.Single(notices.Notices, notice => notice is PatronNotice.QueueMoved)));
    }

    [Fact]
    public async Task Brief_038_rule_7_a_waiting_reservation_of_another_title_moves_nobody()
    {
        var reservations = new FakeListPatronReservationsGateway([ReservationRecords.Reservation(6, priority: 2, titleId: 999)]);
        var notices = new RecordingPatronNoticeGateway();

        await ExecuteAsync(
            new FakeGetPatronGateway(Patron), new FakeCheckOutBookGateway(CheckedOut), new CheckOutBookRequest("42", "MO-0001"),
            reservations: reservations, notices: notices);

        Assert.IsType<PatronNotice.CheckedOut>(Assert.Single(notices.Notices));
    }

    [Fact]
    public async Task Brief_038_rule_7_collecting_a_ready_book_moves_nobody()
    {
        var reservations = new FakeListPatronReservationsGateway([ReservationRecords.Reservation(5, status: "W", priority: 0, titleId: 1232)]);
        var notices = new RecordingPatronNoticeGateway();

        await ExecuteAsync(
            new FakeGetPatronGateway(Patron), new FakeCheckOutBookGateway(CheckedOut), new CheckOutBookRequest("42", "MO-0001"),
            reservations: reservations, notices: notices);

        Assert.IsType<PatronNotice.CheckedOut>(Assert.Single(notices.Notices));
    }

    [Fact]
    public async Task Brief_038_part_3_when_the_reservations_cannot_be_read_the_book_is_checked_out_with_only_its_notice()
    {
        var reservations = new FakeListPatronReservationsGateway([ReservationRecords.Reservation(5, priority: 3, titleId: 1232)])
        {
            Failure = KohaFailure.Unavailable(),
        };
        var checkOut = new FakeCheckOutBookGateway(CheckedOut);
        var notices = new RecordingPatronNoticeGateway();

        var result = await ExecuteAsync(
            new FakeGetPatronGateway(Patron), checkOut, new CheckOutBookRequest("42", "MO-0001"), reservations: reservations, notices: notices);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, checkOut.Calls);
        Assert.IsType<PatronNotice.CheckedOut>(Assert.Single(notices.Notices));
    }

    [Fact]
    public async Task Brief_038_step_13_a_refused_check_out_sends_no_notice()
    {
        var notices = new RecordingPatronNoticeGateway();

        await ExecuteAsync(
            new FakeGetPatronGateway(Patron),
            new FakeCheckOutBookGateway(CheckOutBookGatewayResult.Failed(CheckOutBookOutcome.TooMany)),
            new CheckOutBookRequest("42", "MO-0001"),
            notices: notices);

        Assert.Empty(notices.Actions);
    }

    private static TitleId Title(int value) => TitleId.TryCreate(value, out var titleId) ? titleId : throw new ArgumentOutOfRangeException(nameof(value));

    /// <summary>Koha's availability for a copy set aside for another patron, which never lets brief 045, rule 6, check it out.</summary>
    private static FakeCheckOutAnywayGateway SetAsideForAnother() =>
        new(CheckOutAvailabilityGatewayResult.SetAsideForAnother(
            ReservationId.TryCreate(5, out var reservationId) ? reservationId : throw new InvalidOperationException()));

    private static Task<ApplicationResult<LoanResponse>> ExecuteAsync(
        FakeGetPatronGateway patrons,
        FakeCheckOutBookGateway checkOut,
        CheckOutBookRequest request,
        PatronStanding? standing = null,
        FakeCheckOutAnywayGateway? anyway = null,
        FakeTitleShelfGateway? shelf = null,
        FakeListPatronReservationsGateway? reservations = null,
        RecordingPatronNoticeGateway? notices = null) =>
        new CheckOutBookUseCase(
                patrons,
                standing ?? PatronStandings.Of(),
                checkOut,
                anyway ?? SetAsideForAnother(),
                shelf ?? new FakeTitleShelfGateway(),
                reservations ?? new FakeListPatronReservationsGateway([]),
                notices ?? new RecordingPatronNoticeGateway(),
                LostBookCharges.Of(),
                new FixedTimeProvider(Now))
            .ExecuteAsync(request, TestContext.Current.CancellationToken);
}
