using Minioasis.Application.Items.Models;
using Minioasis.Application.Notices.Models;
using Minioasis.Application.Returns.Errors;
using Minioasis.Application.Returns.Models;
using Minioasis.Application.Returns.Outcomes;
using Minioasis.Application.Returns.Requests;
using Minioasis.Application.Returns.Responses;
using Minioasis.Application.Returns.Results;
using Minioasis.Application.Returns.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Minioasis.Application.Tests.Returns.TestDoubles;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Minioasis.Application.Titles.Models;
using Xunit;

namespace Minioasis.Application.Tests.Returns.UseCases;

public sealed class ReturnBookUseCaseTests
{
    [Fact]
    public async Task Rule_008_1_a_request_without_a_barcode_string_is_invalid_and_koha_is_not_called()
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(ReturnRecords.Book()));

        var result = await ExecuteAsync(gateway, barcode: null);

        AssertError(result, RequestErrorDefinitions.InvalidRequest);
        Assert.Equal(0, gateway.Calls);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \t\r\n  ")]
    [InlineData("123456789012345678901234567890123")]
    [InlineData(" 123456789012345678901234567890123 ")]
    public async Task Rule_008_1_a_barcode_that_is_empty_or_longer_than_32_characters_after_trimming_is_refused(string barcode)
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(ReturnRecords.Book()));

        var result = await ExecuteAsync(gateway, barcode);

        AssertError(result, ReturnErrorDefinitions.InvalidBarcode);
        Assert.Equal(0, gateway.Calls);
    }

    [Theory]
    [InlineData("  mo-30001\t", "mo-30001")]
    [InlineData("12345678901234567890123456789012", "12345678901234567890123456789012")]
    [InlineData("  12345678901234567890123456789012  ", "12345678901234567890123456789012")]
    [InlineData("X", "X")]
    public async Task Rule_008_1_and_2_sends_the_trimmed_barcode_in_its_letter_case_once(string barcode, string sent)
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(ReturnRecords.Book()));

        var result = await ExecuteAsync(gateway, barcode);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, gateway.Calls);
        Assert.Equal(sent, gateway.LastBarcode!.Value);
    }

    [Fact]
    public async Task Rule_008_3_and_7_a_returned_book_keeps_kohas_date_times_and_names_the_patron()
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(ReturnRecords.Book(ReturnRecords.Patron())));

        var result = await ExecuteAsync(gateway, "30001");

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new BookReturnResponse(
                "12",
                "30001",
                "The Little Prince",
                ReturnRecords.At("2026-12-08T10:15:00+08:00"),
                ReturnRecords.At("2026-12-20T23:59:00+08:00"),
                DaysLate: 0,
                Damaged: false,
                new ReturnPersonResponse("42", "1043", "Mei Ling Tan"),
                Reservation: null),
            result.Value);
        Assert.Equal(TimeSpan.FromHours(8), result.Value.ReturnedAt.Offset);
    }

    [Theory]
    [InlineData("Mei Ling", "Tan", "Mei Ling Tan")]
    [InlineData(null, "Tan", "Tan")]
    [InlineData("", "Tan", "Tan")]
    [InlineData("Mei Ling", null, "Mei Ling")]
    [InlineData("Mei Ling", " ", "Mei Ling")]
    public async Task Rule_008_5_the_name_is_the_first_name_a_space_and_the_last_name_or_the_one_part_koha_holds(
        string? firstName,
        string? lastName,
        string name)
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(ReturnRecords.Book(ReturnRecords.Patron(firstName: firstName, lastName: lastName))));

        var result = await ExecuteAsync(gateway, "30001");

        Assert.Equal(name, result.Value!.Patron!.Name);
    }

    [Fact]
    public async Task Rule_008_5_a_return_without_a_patron_has_no_patron()
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(ReturnRecords.Book(patron: null)));

        var result = await ExecuteAsync(gateway, "30001");

        Assert.Null(result.Value!.Patron);
    }

    [Fact]
    public async Task Rule_008_4_a_reservation_set_aside_names_the_reader_and_no_error()
    {
        var reader = ReturnRecords.Patron(57, "219", "Zhi Hao", "Wang");
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(ReturnRecords.Book(reservation: FoundReservation.SetAsideFor(reader))));

        var result = await ExecuteAsync(gateway, "30001");

        Assert.Equal(new ReservationResponse(true, null, new ReturnPersonResponse("57", "219", "Zhi Hao Wang"), null), result.Value!.Reservation);
    }

    [Fact]
    public async Task Rule_008_4_a_reservation_set_aside_without_a_reader_has_no_reader()
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(ReturnRecords.Book(reservation: FoundReservation.SetAsideFor(null))));

        var result = await ExecuteAsync(gateway, "30001");

        Assert.Equal(new ReservationResponse(true, null, null, null), result.Value!.Reservation);
    }

    [Fact]
    public async Task Rule_008_4_a_reservation_not_set_aside_is_still_a_return_with_the_internal_code_and_kohas_cause()
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(
            ReturnRecords.Book(ReturnRecords.Patron(), FoundReservation.NotSetAside("hold_auto_fill_failed error_code hold_not_found"))));

        var result = await ExecuteAsync(gateway, "30001");

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new ReservationResponse(false, "returns.reservation_not_set_aside", null, "hold_auto_fill_failed error_code hold_not_found"),
            result.Value.Reservation);
        Assert.Equal(ReturnErrorDefinitions.ReservationNotSetAside.Code, result.Value.Reservation!.ErrorCode);
    }

    [Theory]
    [InlineData(ReturnBookOutcome.BookNotFound)]
    [InlineData(ReturnBookOutcome.NotOnLoan)]
    [InlineData(ReturnBookOutcome.Refused)]
    [InlineData(ReturnBookOutcome.Withdrawn)]
    public async Task Rules_008_3_and_055_5_each_answer_staff_can_act_on_carries_the_trimmed_barcode(ReturnBookOutcome outcome)
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Failed(outcome));

        var result = await ExecuteAsync(gateway, "  30001 ");

        var expected = outcome switch
        {
            ReturnBookOutcome.BookNotFound => ReturnErrorDefinitions.BookNotFound,
            ReturnBookOutcome.NotOnLoan => ReturnErrorDefinitions.NotOnLoan,
            ReturnBookOutcome.Withdrawn => ReturnErrorDefinitions.Withdrawn,
            _ => ReturnErrorDefinitions.Refused,
        };
        AssertError(result, expected);
        Assert.Equal("30001", result.Error!.Metadata["barcode"]);
    }

    /// <summary>
    /// The return time, the due time, and the days late of brief 044, rule 1, in the library's time zone of
    /// <see cref="LibraryCalendars"/>, Kuala Lumpur (UTC+8).
    /// </summary>
    public static TheoryData<string, string, int> Lateness => new()
    {
        // Before the due time, and exactly at it, is on time.
        { "2026-12-08T10:15:00+08:00", "2026-12-20T23:59:00+08:00", 0 },
        { "2026-12-20T23:59:00+08:00", "2026-12-20T23:59:00+08:00", 0 },
        { "2026-12-20T15:59:00+00:00", "2026-12-20T23:59:00+08:00", 0 },
        // After the due time on the same library date is late by 1 day.
        { "2026-12-20T15:00:00+08:00", "2026-12-20T10:00:00+08:00", 1 },
        { "2026-12-20T23:59:01+08:00", "2026-12-20T23:59:00+08:00", 1 },
        // The next library date, and three library dates later.
        { "2026-12-21T00:10:00+08:00", "2026-12-20T23:59:00+08:00", 1 },
        { "2026-12-23T09:00:00+08:00", "2026-12-20T23:59:00+08:00", 3 },
        // The dates are the library's, not UTC's: in UTC, these are 2 days apart.
        { "2026-12-22T16:30:00+00:00", "2026-12-20T15:59:00+00:00", 3 },
        // The dates are the library's, not those at the offset that Koha wrote.
        { "2026-12-22T17:00:00+00:00", "2026-12-20T23:59:00+08:00", 3 },
    };

    [Theory]
    [MemberData(nameof(Lateness))]
    public async Task Rule_044_1_a_return_is_late_by_the_library_dates_from_its_due_date_to_its_return(
        string returnedAt,
        string dueAt,
        int daysLate)
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(ReturnRecords.Book(returnedAt: returnedAt, dueAt: dueAt)));

        var result = await ExecuteAsync(gateway, "30001");

        Assert.Equal(daysLate, result.Value!.DaysLate);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Rule_044_2_the_answer_is_damaged_as_koha_holds_the_returned_copy(bool damaged)
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(ReturnRecords.Book(damaged: damaged)));

        var result = await ExecuteAsync(gateway, "30001");

        Assert.Equal(damaged, result.Value!.Damaged);
    }

    [Fact]
    public async Task Rule_044_3_with_damaged_the_copy_is_found_then_marked_damaged_then_returned_each_once()
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(ReturnRecords.Book(damaged: true)))
        {
            Copy = Copy(onLoan: true, damaged: false),
        };

        var result = await ExecuteAsync(gateway, " 30001 ", damaged: true);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.Damaged);
        Assert.Equal(["find", "mark 12 17", "return"], gateway.Log);
        Assert.Equal("30001", gateway.LastBarcode!.Value);
    }

    [Fact]
    public async Task Rule_044_3_when_the_mark_fails_the_book_is_not_returned_and_nothing_is_repeated()
    {
        var failure = new KohaFailedException(KohaErrorDefinitions.Unavailable, "Koha timed out.");
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(ReturnRecords.Book()))
        {
            Copy = Copy(onLoan: true, damaged: false),
            MarkFailure = failure,
        };

        var thrown = await Assert.ThrowsAsync<KohaFailedException>(() => ExecuteAsync(gateway, "30001", damaged: true));

        Assert.Same(failure, thrown);
        Assert.Equal(["find", "mark 12 17"], gateway.Log);
    }

    [Fact]
    public async Task Part_044_5_when_the_read_fails_nothing_is_written_and_the_failure_reaches_staff()
    {
        var failure = new KohaFailedException(KohaErrorDefinitions.Unavailable, "Koha timed out.");
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(ReturnRecords.Book()))
        {
            Copy = Copy(onLoan: true, damaged: false),
            FindFailure = failure,
        };

        var thrown = await Assert.ThrowsAsync<KohaFailedException>(() => ExecuteAsync(gateway, "30001", damaged: true));

        Assert.Same(failure, thrown);
        Assert.Equal(["find"], gateway.Log);
    }

    [Fact]
    public async Task Part_044_5_and_rule_3_when_the_return_fails_after_the_mark_it_is_not_retried()
    {
        var failure = new KohaFailedException(KohaErrorDefinitions.Unavailable, "Koha timed out.");
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(ReturnRecords.Book()))
        {
            Copy = Copy(onLoan: true, damaged: false),
            ReturnFailure = failure,
        };

        var thrown = await Assert.ThrowsAsync<KohaFailedException>(() => ExecuteAsync(gateway, "30001", damaged: true));

        Assert.Same(failure, thrown);
        Assert.Equal(["find", "mark 12 17", "return"], gateway.Log);
    }

    [Theory]
    [InlineData(ReturnBookOutcome.NotOnLoan)]
    [InlineData(ReturnBookOutcome.Refused)]
    public async Task Rule_044_3_and_7_a_return_that_koha_refuses_after_the_mark_is_answered_as_brief_008_says(ReturnBookOutcome outcome)
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Failed(outcome))
        {
            Copy = Copy(onLoan: true, damaged: false),
        };

        var result = await ExecuteAsync(gateway, "30001", damaged: true);

        AssertError(result, outcome == ReturnBookOutcome.NotOnLoan ? ReturnErrorDefinitions.NotOnLoan : ReturnErrorDefinitions.Refused);
        Assert.Equal(["find", "mark 12 17", "return"], gateway.Log);
    }

    [Fact]
    public async Task Rule_044_4_with_damaged_an_unknown_barcode_is_not_found_and_nothing_is_written()
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(ReturnRecords.Book())) { Copy = null };

        var result = await ExecuteAsync(gateway, " 30001 ", damaged: true);

        AssertError(result, ReturnErrorDefinitions.BookNotFound);
        Assert.Equal("30001", result.Error!.Metadata["barcode"]);
        Assert.Equal(["find"], gateway.Log);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Rule_044_4_with_damaged_a_copy_not_on_loan_is_not_on_loan_and_nothing_is_written(bool damaged)
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(ReturnRecords.Book()))
        {
            Copy = Copy(onLoan: false, damaged),
        };

        var result = await ExecuteAsync(gateway, " 30001 ", damaged: true);

        AssertError(result, ReturnErrorDefinitions.NotOnLoan);
        Assert.Equal("30001", result.Error!.Metadata["barcode"]);
        Assert.Equal(["find"], gateway.Log);
    }

    [Fact]
    public async Task Rule_044_5_with_damaged_a_copy_already_damaged_is_not_marked_again_and_is_returned()
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(ReturnRecords.Book(damaged: true)))
        {
            Copy = Copy(onLoan: true, damaged: true),
        };

        var result = await ExecuteAsync(gateway, "30001", damaged: true);

        Assert.True(result.Value!.Damaged);
        Assert.Equal(["find", "return"], gateway.Log);
    }

    [Fact]
    public async Task Rule_044_7_without_damaged_only_the_return_is_sent()
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(ReturnRecords.Book()))
        {
            Copy = Copy(onLoan: true, damaged: false),
        };

        var result = await ExecuteAsync(gateway, "30001", damaged: false);

        Assert.True(result.IsSuccess);
        Assert.Equal(["return"], gateway.Log);
    }

    [Fact]
    public async Task Rule_044_7_with_damaged_an_invalid_barcode_is_refused_without_calling_koha()
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(ReturnRecords.Book()))
        {
            Copy = Copy(onLoan: true, damaged: false),
        };

        var result = await ExecuteAsync(gateway, " ", damaged: true);

        AssertError(result, ReturnErrorDefinitions.InvalidBarcode);
        Assert.Empty(gateway.Log);
    }

    [Fact]
    public async Task Brief_038_step_13_the_borrower_is_told_and_a_book_set_aside_tells_the_reader_and_moves_the_queue()
    {
        var reader = ReturnRecords.Patron(7, "0007");
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(
            ReturnRecords.Book(ReturnRecords.Patron(), FoundReservation.SetAsideFor(reader))));
        var notices = new RecordingPatronNoticeGateway();

        await ExecuteAsync(gateway, "30001", notices: notices);

        var title = TitleId.TryCreate(12, out var titleId) ? titleId : throw new InvalidOperationException();
        Assert.Equal(
            [
                new PatronNotice.CheckedIn(ReturnRecords.Patron().Id, "1043", "The Little Prince"),
                new PatronNotice.ReadyForCollection(reader.Id, "0007", title, "The Little Prince", LastDay: null),
                new PatronNotice.QueueMoved(title, "The Little Prince", FromPlace: null, ToPlace: null),
            ],
            Assert.Single(notices.Actions));
    }

    [Fact]
    public async Task Brief_038_step_13_a_reservation_that_koha_did_not_set_aside_tells_only_the_borrower()
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(
            ReturnRecords.Book(ReturnRecords.Patron(), FoundReservation.NotSetAside("hold_auto_fill_failed"))));
        var notices = new RecordingPatronNoticeGateway();

        await ExecuteAsync(gateway, "30001", notices: notices);

        Assert.IsType<PatronNotice.CheckedIn>(Assert.Single(notices.Notices));
    }

    [Fact]
    public async Task Brief_038_step_13_a_refused_return_sends_no_notice()
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Failed(ReturnBookOutcome.NotOnLoan));
        var notices = new RecordingPatronNoticeGateway();

        await ExecuteAsync(gateway, "30001", notices: notices);

        Assert.Empty(notices.Actions);
    }

    private static CopyToReturn Copy(bool onLoan, bool damaged) =>
        new(
            TitleId.TryCreate(12, out var titleId) ? titleId : throw new InvalidOperationException(),
            ItemId.TryCreate(17, out var itemId) ? itemId : throw new InvalidOperationException(),
            onLoan,
            damaged);

    private static void AssertError(ApplicationResult<BookReturnResponse> result, ApplicationErrorDefinition expected) =>
        Assert.True(
            !result.IsSuccess && ReferenceEquals(expected, result.Error.Definition),
            $"Expected {expected.Code}, got {(result.IsSuccess ? "success" : result.Error.Definition.Code)}.");

    private static Task<ApplicationResult<BookReturnResponse>> ExecuteAsync(
        FakeReturnBookGateway gateway,
        string? barcode,
        bool damaged = false,
        RecordingPatronNoticeGateway? notices = null) =>
        new ReturnBookUseCase(gateway, notices ?? new RecordingPatronNoticeGateway(), LibraryCalendars.On())
            .ExecuteAsync(new ReturnBookRequest(barcode, damaged), TestContext.Current.CancellationToken);
}
