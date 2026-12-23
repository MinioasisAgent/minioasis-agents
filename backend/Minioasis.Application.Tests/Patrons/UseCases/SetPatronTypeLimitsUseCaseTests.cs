using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Minioasis.Application.Tests.Shared.TestDoubles;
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
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Behavior_004_13_names_the_earlier_limit_when_two_are_not_valid()
    {
        var result = await ExecuteAsync(Koha(), Request("GOLD", "100", "366", "2", "14", "0.5"));

        Assert.Equal("patron_types.invalid_book_limit", result.Error!.Definition.Code);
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
        Assert.Equal(["categories"], koha.Calls);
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

    [Fact]
    public async Task Behavior_004_15_a_failure_of_the_write_of_the_limits_reaches_the_caller()
    {
        var koha = Koha();
        koha.SetFailure = KohaFailure.Unavailable();

        await Assert.ThrowsAsync<KohaFailedException>(() => ExecuteAsync(koha, Request("GOLD", "3", "21", "2", "14", "0.5")));

        Assert.Equal(["categories", "rules", "set GOLD"], koha.Calls);
    }

    /// <summary>
    /// Brief 051, rule 2: the deposit of the type's category and the book limit of the request give the cap, and the
    /// price limit is on only when the deposit is not above 0 or the book limit of the request is 0, whatever Koha holds
    /// now.
    /// </summary>
    [Theory]
    [InlineData(50, "3", "16.67", false)]
    [InlineData(60, "3", "20", false)]
    [InlineData(60, "4", "15", false)]
    [InlineData(1, "3", "0.34", false)]
    [InlineData(0, "3", null, true)]
    [InlineData(null, "3", null, true)]
    [InlineData(50, "0", null, true)]
    [InlineData(0, "0", null, true)]
    public async Task Rule_051_2_sets_the_fine_cap_and_the_price_limit_from_the_categorys_deposit_and_the_requests_book_limit(
        int? deposit,
        string bookLimit,
        string? fineCap,
        bool fineStopsAtPrice)
    {
        var koha = new FakePatronTypeKoha(
            new PatronCategory("GOLD", "Gold", 30m, IsStaff: false, Deposit: deposit),
            new PatronCategory("SILVER", "Silver", 30m, IsStaff: false, Deposit: 99))
        {
            Rules = [new PatronTypeRuleEntry("GOLD", new StoredPatronTypeLimits(9, 21, 2, 14, 0.5m, 5, 3, FineCap: 7m, FineStopsAtPrice: !fineStopsAtPrice))],
        };

        var result = await ExecuteAsync(koha, Request("GOLD", bookLimit, "21", "2", "14", "0.5"));

        Assert.True(result.IsSuccess);
        Assert.Equal(["categories", "rules", "set GOLD"], koha.Calls);
        Assert.Equal(fineCap is null ? null : decimal.Parse(fineCap, System.Globalization.CultureInfo.InvariantCulture), koha.SetFineCap);
        Assert.Equal(fineStopsAtPrice, koha.SetFineStopsAtPrice);
    }

    private static PatronTypeRuleEntry Fine(string stored) =>
        new("GOLD", new StoredPatronTypeLimits(3, 21, 2, 14, decimal.Parse(stored, System.Globalization.CultureInfo.InvariantCulture), 5, 3));

    private static FakePatronTypeKoha Koha(params PatronTypeRuleEntry[] rules) => new(
        new PatronCategory("GOLD", "Gold", 30m, IsStaff: false),
        new PatronCategory("STAFF", "Staff", 0m, IsStaff: true))
    {
        Rules = rules,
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
        new(
            id,
            Numbers.Read(bookLimit),
            Numbers.Read(loanDays),
            Numbers.Read(renewals),
            Numbers.Read(renewalDays),
            Numbers.Read(finePerDay),
            Numbers.Read(reservationsAllowed),
            Numbers.Read(pickupDays));
}
