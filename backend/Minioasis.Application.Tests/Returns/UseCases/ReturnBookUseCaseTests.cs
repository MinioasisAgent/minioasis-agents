using Minioasis.Application.Returns.Errors;
using Minioasis.Application.Returns.Models;
using Minioasis.Application.Returns.Outcomes;
using Minioasis.Application.Returns.Requests;
using Minioasis.Application.Returns.Responses;
using Minioasis.Application.Returns.Results;
using Minioasis.Application.Returns.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Returns.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Returns.UseCases;

public sealed class ReturnBookUseCaseTests
{
    [Fact]
    public async Task Rule_008_1_a_request_without_a_barcode_string_is_invalid_and_koha_is_not_called()
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(ReturnRecords.Book()));

        var result = await ExecuteAsync(gateway, barcode: null);

        AssertError(result, ReturnErrorDefinitions.InvalidRequest);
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
    public async Task Rule_008_3_and_7_a_returned_book_keeps_kohas_date_times_and_names_the_member()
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

        Assert.Equal(name, result.Value!.Member!.Name);
    }

    [Fact]
    public async Task Rule_008_5_a_return_without_a_patron_has_no_member()
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Returned(ReturnRecords.Book(member: null)));

        var result = await ExecuteAsync(gateway, "30001");

        Assert.Null(result.Value!.Member);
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
    public async Task Rule_008_3_each_answer_staff_can_act_on_carries_the_trimmed_barcode(ReturnBookOutcome outcome)
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Failed(outcome));

        var result = await ExecuteAsync(gateway, "  30001 ");

        var expected = outcome switch
        {
            ReturnBookOutcome.BookNotFound => ReturnErrorDefinitions.BookNotFound,
            ReturnBookOutcome.NotOnLoan => ReturnErrorDefinitions.NotOnLoan,
            _ => ReturnErrorDefinitions.Refused,
        };
        AssertError(result, expected);
        Assert.Equal("30001", result.Error!.Metadata["barcode"]);
        Assert.Equal(ReturnOperationNames.Return, result.Error.Operation);
    }

    [Theory]
    [InlineData(ReturnBookOutcome.AuthenticationFailed)]
    [InlineData(ReturnBookOutcome.InvalidResponse)]
    [InlineData(ReturnBookOutcome.Unavailable)]
    public async Task Rule_008_3_a_failure_of_koha_is_the_masked_failure_of_brief_001(ReturnBookOutcome outcome)
    {
        var gateway = new FakeReturnBookGateway(ReturnBookGatewayResult.Failed(outcome));

        var result = await ExecuteAsync(gateway, "30001");

        AssertError(result, outcome switch
        {
            ReturnBookOutcome.AuthenticationFailed => KohaErrorDefinitions.AuthenticationFailed,
            ReturnBookOutcome.InvalidResponse => KohaErrorDefinitions.InvalidResponse,
            _ => KohaErrorDefinitions.Unavailable,
        });
        Assert.False(result.Error!.Definition.IsClientVisible);
        Assert.Equal(1, gateway.Calls);
    }

    private static void AssertError(ApplicationResult<BookReturnResponse> result, ApplicationErrorDefinition expected) =>
        Assert.True(
            !result.IsSuccess && ReferenceEquals(expected, result.Error.Definition),
            $"Expected {expected.Code}, got {(result.IsSuccess ? "success" : result.Error.Definition.Code)}.");

    private static Task<ApplicationResult<BookReturnResponse>> ExecuteAsync(FakeReturnBookGateway gateway, string? barcode) =>
        new ReturnBookUseCase(gateway).ExecuteAsync(new ReturnBookRequest(barcode), TestContext.Current.CancellationToken);
}
