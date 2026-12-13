using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Patrons.UseCases;

/// <summary>
/// The change of the limits of a patron type (brief 004, part 3; behaviors 12 to 15 at the use case).
/// </summary>
public sealed class SetPatronTypeLimitsUseCaseTests
{
    [Fact]
    public async Task Behavior_004_12_and_023_10_sets_the_seven_limits_of_an_existing_patron_type()
    {
        var koha = Koha();

        var result = await ExecuteAsync(koha, Request("GOLD", "4", "7", "1", "5", "1.25", "0", "99"));

        Assert.True(result.IsSuccess);
        Assert.Equal(new SetPatronTypeLimitsResponse("GOLD"), result.Value);
        Assert.Equal(["categories", "rules", "set GOLD"], koha.Calls);
        Assert.Equal(
            (4, 7, 1, 5, 1.25m),
            (koha.SetLimits!.BookLimit, koha.SetLimits.LoanDays, koha.SetLimits.Renewals, koha.SetLimits.RenewalDays, koha.SetLimits.FinePerDay));
        Assert.Equal((0, 99), (koha.SetLimits.ReservationsAllowed, koha.SetLimits.PickupDays));
    }

    public static TheoryData<int, string> FieldErrors => new()
    {
        { 0, "patron_types.invalid_book_limit" },
        { 1, "patron_types.invalid_loan_days" },
        { 2, "patron_types.invalid_renewals" },
        { 3, "patron_types.invalid_renewal_days" },
        { 4, "patron_types.invalid_fine_per_day" },
        { 5, "patron_types.invalid_reservations" },
        { 6, "patron_types.invalid_pickup_days" },
    };

    [Theory]
    [MemberData(nameof(FieldErrors))]
    public async Task Behavior_004_13_answers_an_invalid_limit_with_its_code_and_does_not_call_koha(int index, string code)
    {
        var koha = Koha();
        string?[] values = ["3", "21", "2", "14", "0.5", "5", "3"];
        values[index] = null;

        var result = await ExecuteAsync(koha, Request("GOLD", values[0], values[1], values[2], values[3], values[4], values[5], values[6]));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("patron_types.set_limits", result.Error.Operation);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Behavior_004_13_names_the_earlier_limit_when_two_are_not_valid()
    {
        var result = await ExecuteAsync(Koha(), Request("GOLD", "0", "0", "2", "14", "0.5"));

        Assert.Equal("patron_types.invalid_book_limit", result.Error!.Definition.Code);
    }

    [Fact]
    public async Task Behavior_004_13_answers_a_malformed_body_with_invalid_request_and_does_not_call_koha()
    {
        var koha = Koha();

        var result = await ExecuteAsync(koha, SetPatronTypeLimitsRequest.Malformed("GOLD"));

        Assert.Equal("patron_types.invalid_request", result.Error!.Definition.Code);
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData("UNKNOWN")]
    [InlineData("STAFF")]
    [InlineData("gold")]
    [InlineData("Gold")]
    [InlineData("GOLD ")]
    [InlineData("")]
    public async Task Behavior_004_14_answers_404_for_an_id_that_no_patron_type_has_and_does_not_send_the_rules(string id)
    {
        var koha = Koha();

        var result = await ExecuteAsync(koha, Request(id, "3", "21", "2", "14", "0.5"));

        Assert.Equal("patron_types.not_found", result.Error!.Definition.Code);
        Assert.Equal("patron_types.set_limits", result.Error.Operation);
        Assert.Equal(["categories"], koha.Calls);
    }

    public static TheoryData<ListOutcome, string> ReadFailures => new()
    {
        { ListOutcome.AuthenticationFailed, KohaErrorDefinitions.AuthenticationFailed.Code },
        { ListOutcome.InvalidResponse, KohaErrorDefinitions.InvalidResponse.Code },
        { ListOutcome.Unavailable, KohaErrorDefinitions.Unavailable.Code },
    };

    [Theory]
    [MemberData(nameof(ReadFailures))]
    public async Task Behavior_004_15_a_failure_of_the_read_gives_its_error_and_the_rules_are_not_sent(ListOutcome outcome, string code)
    {
        var koha = new FakePatronTypeKoha { Categories = ListGatewayResult<PatronCategory>.Failed(outcome) };

        var result = await ExecuteAsync(koha, Request("GOLD", "3", "21", "2", "14", "0.5"));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("patron_types.set_limits", result.Error.Operation);
        Assert.Equal(["categories"], koha.Calls);
    }

    public static TheoryData<PatronTypeWriteOutcome, string> WriteFailures => new()
    {
        { PatronTypeWriteOutcome.AuthenticationFailed, KohaErrorDefinitions.AuthenticationFailed.Code },
        { PatronTypeWriteOutcome.InvalidResponse, KohaErrorDefinitions.InvalidResponse.Code },
        { PatronTypeWriteOutcome.Unavailable, KohaErrorDefinitions.Unavailable.Code },
    };

    [Theory]
    [MemberData(nameof(WriteFailures))]
    public async Task Behavior_004_15_a_failure_of_the_rules_gives_its_error(PatronTypeWriteOutcome outcome, string code)
    {
        var koha = Koha();
        koha.Set = outcome;

        var result = await ExecuteAsync(koha, Request("GOLD", "3", "21", "2", "14", "0.5"));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("patron_types.set_limits", result.Error.Operation);
        Assert.Equal(["categories", "rules", "set GOLD"], koha.Calls);
    }

    [Theory]
    [InlineData("0.5", "0.5")]
    [InlineData("0.50", "0.5")]
    [InlineData("1.25", "1.25")]
    [InlineData("0.5", "0.500000")]
    [InlineData("0", "0")]
    public async Task Rule_028_6_accepts_the_fine_that_koha_holds_compared_in_cents(string finePerDay, string stored)
    {
        var koha = Koha(Fine(stored));

        var result = await ExecuteAsync(koha, Request("GOLD", "3", "21", "2", "14", finePerDay));

        Assert.True(result.IsSuccess);
        Assert.Equal(["categories", "rules", "set GOLD"], koha.Calls);
    }

    [Theory]
    [InlineData("0.51", "0.5")]
    [InlineData("0", "0.5")]
    [InlineData("0.5", "0")]
    [InlineData("2", "1.99")]
    public async Task Rule_028_6_refuses_a_fine_that_differs_from_the_fine_koha_holds_and_writes_nothing(string finePerDay, string stored)
    {
        var koha = Koha(Fine(stored));

        var result = await ExecuteAsync(koha, Request("GOLD", "3", "21", "2", "14", finePerDay));

        Assert.Equal("patron_types.fine_fixed", result.Error!.Definition.Code);
        Assert.Equal(ApplicationErrorCategory.Conflict, result.Error.Definition.Category);
        Assert.Equal("patron_types.set_limits", result.Error.Operation);
        Assert.Equal(["categories", "rules"], koha.Calls);
    }

    [Fact]
    public async Task Rule_028_6_accepts_any_valid_fine_when_the_fine_is_not_set()
    {
        var koha = Koha(new PatronTypeRuleEntry("GOLD", new StoredPatronTypeLimits(3, 21, 2, 14, null, 5, 3)));

        var result = await ExecuteAsync(koha, Request("GOLD", "3", "21", "2", "14", "0.75"));

        Assert.True(result.IsSuccess);
        Assert.Equal(0.75m, koha.SetLimits!.FinePerDay);
    }

    [Fact]
    public async Task Rule_028_6_compares_with_the_rules_of_the_type_and_of_no_other()
    {
        var koha = Koha(
            new PatronTypeRuleEntry("SILVER", new StoredPatronTypeLimits(3, 21, 2, 14, 0.2m, 5, 3)),
            new PatronTypeRuleEntry("gold", new StoredPatronTypeLimits(3, 21, 2, 14, 0.3m, 5, 3)));

        var result = await ExecuteAsync(koha, Request("GOLD", "3", "21", "2", "14", "0.75"));

        Assert.True(result.IsSuccess);
    }

    [Theory]
    [MemberData(nameof(ReadFailures))]
    public async Task Rule_028_6_a_failure_of_the_read_of_the_rules_gives_its_error_and_nothing_is_written(ListOutcome outcome, string code)
    {
        var koha = Koha();
        koha.Rules = ListGatewayResult<PatronTypeRuleEntry>.Failed(outcome);

        var result = await ExecuteAsync(koha, Request("GOLD", "3", "21", "2", "14", "0.5"));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("patron_types.set_limits", result.Error.Operation);
        Assert.Equal(["categories", "rules"], koha.Calls);
    }

    private static PatronTypeRuleEntry Fine(string stored) =>
        new("GOLD", new StoredPatronTypeLimits(3, 21, 2, 14, decimal.Parse(stored, System.Globalization.CultureInfo.InvariantCulture), 5, 3));

    private static FakePatronTypeKoha Koha(params PatronTypeRuleEntry[] rules) => new(
        new PatronCategory("GOLD", "Gold", 30m, IsStaff: false),
        new PatronCategory("STAFF", "Staff", 0m, IsStaff: true))
    {
        Rules = ListGatewayResult<PatronTypeRuleEntry>.Listed(rules),
    };

    private static Task<ApplicationResult<SetPatronTypeLimitsResponse>> ExecuteAsync(
        FakePatronTypeKoha koha,
        SetPatronTypeLimitsRequest request) =>
        new SetPatronTypeLimitsUseCase(koha, koha, koha).ExecuteAsync(request, TestContext.Current.CancellationToken);

    private static SetPatronTypeLimitsRequest Request(
        string id,
        string? bookLimit,
        string? loanDays,
        string? renewals,
        string? renewalDays,
        string? finePerDay,
        string? reservationsAllowed = "5",
        string? pickupDays = "3") =>
        new(id, bookLimit, loanDays, renewals, renewalDays, finePerDay, reservationsAllowed, pickupDays);
}
