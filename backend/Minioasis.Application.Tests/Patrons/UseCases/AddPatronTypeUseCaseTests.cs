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
/// The add of a patron type (brief 004, part 3; behaviors 4 to 10 at the use case).
/// </summary>
public sealed class AddPatronTypeUseCaseTests
{
    [Fact]
    public async Task Behavior_004_04_creates_the_category_then_sets_its_rules_and_answers_with_the_values_of_the_request()
    {
        var koha = new FakePatronTypeKoha(new PatronCategory("SPIKE", "Spike", 0m, IsStaff: false));

        var result = await ExecuteAsync(koha, Request(name: "  3-book patron  ", enrolmentFee: "10.50"));

        Assert.True(result.IsSuccess);
        Assert.Equal(new PatronTypeResponse("3BOOKPATRO", "3-book patron", 10.5m, 12, 3, 21, 2, 14, 0.5m, 16.67m, 16.67m, false, false, 5, 3, new DateOnly(2027, 12, 11), 50), result.Value);
        Assert.Equal(["categories", "create 3BOOKPATRO", "set 3BOOKPATRO"], koha.Calls);
        Assert.Equal("3-book patron", koha.CreatedType!.Name);
        Assert.Equal(10.5m, koha.CreatedType.EnrolmentFee);
        Assert.Equal(12, koha.CreatedType.MembershipMonths);
        Assert.Equal(50, koha.CreatedType.Deposit);
        Assert.Same(koha.CreatedType.Limits, koha.SetLimits);
    }

    /// <summary>
    /// Brief 051, rules 1 and 2: the deposit divided by the book limit of the request, rounded up to whole cents, is sent
    /// with the other limits and answered as both caps, with the price limit off; a deposit of 0 or a book limit of 0
    /// sends and answers no cap, with the price limit on.
    /// </summary>
    [Theory]
    [InlineData("50", "3", "16.67", false)]
    [InlineData("60", "3", "20", false)]
    [InlineData("100", "7", "14.29", false)]
    [InlineData("10", "3", "3.34", false)]
    [InlineData("1", "3", "0.34", false)]
    [InlineData("99999", "1", "99999", false)]
    [InlineData("0", "3", null, true)]
    [InlineData("50", "0", null, true)]
    [InlineData("0", "0", null, true)]
    public async Task Rule_051_1_and_2_sets_and_answers_the_fine_cap_and_the_price_limit_of_the_deposit_and_the_book_limit(
        string deposit,
        string bookLimit,
        string? fineCap,
        bool fineStopsAtPrice)
    {
        var koha = new FakePatronTypeKoha();
        var expected = fineCap is null ? (decimal?)null : decimal.Parse(fineCap, System.Globalization.CultureInfo.InvariantCulture);

        var result = await ExecuteAsync(koha, Request(deposit: deposit, bookLimit: bookLimit));

        Assert.True(result.IsSuccess);
        Assert.Equal(expected, koha.SetFineCap);
        Assert.Equal((expected, expected), (result.Value.FineCap, result.Value.FineCapToSet));
        Assert.Equal(fineStopsAtPrice, koha.SetFineStopsAtPrice);
        Assert.Equal((fineStopsAtPrice, fineStopsAtPrice), (result.Value.FineStopsAtPrice, result.Value.FineStopsAtPriceToSet));
    }

    public static TheoryData<PatronTypeField, string> FieldErrors => new()
    {
        { PatronTypeField.Name, "patron_types.invalid_name" },
        { PatronTypeField.BookLimit, "patron_types.invalid_book_limit" },
        { PatronTypeField.EnrolmentFee, "patron_types.invalid_enrolment_fee" },
        { PatronTypeField.MembershipMonths, "patron_types.invalid_membership_months" },
        { PatronTypeField.LoanDays, "patron_types.invalid_loan_days" },
        { PatronTypeField.Renewals, "patron_types.invalid_renewals" },
        { PatronTypeField.RenewalDays, "patron_types.invalid_renewal_days" },
        { PatronTypeField.FinePerDay, "patron_types.invalid_fine_per_day" },
        { PatronTypeField.ReservationsAllowed, "patron_types.invalid_reservations" },
        { PatronTypeField.PickupDays, "patron_types.invalid_pickup_days" },
        { PatronTypeField.Deposit, "patron_types.invalid_deposit" },
    };

    [Theory]
    [MemberData(nameof(FieldErrors))]
    public async Task Behavior_004_05_answers_an_invalid_field_with_its_code_and_does_not_call_koha(
        PatronTypeField field,
        string code)
    {
        var koha = new FakePatronTypeKoha();

        var result = await ExecuteAsync(koha, RequestWithout(field));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Behavior_004_06_names_the_earlier_field_when_two_are_not_valid()
    {
        var koha = new FakePatronTypeKoha();

        var result = await ExecuteAsync(koha, Request(bookLimit: "100", loanDays: "366"));

        Assert.Equal("patron_types.invalid_book_limit", result.Error!.Definition.Code);
    }

    [Theory]
    [InlineData("Gold", "Gold")]
    [InlineData("Gold", "gOLD")]
    [InlineData("Gold", "  Gold  ")]
    [InlineData("  Gold ", "Gold")]
    [InlineData("3-book patron", "3-BOOK PATRON")]
    [InlineData("3-book patron", "\u00A03-book patron\t")]
    [InlineData("ÄPFEL", "äpfel")]
    public async Task Behavior_004_08_answers_409_for_a_name_that_a_patron_type_already_has_and_sends_nothing_after_the_read(
        string existing,
        string name)
    {
        var koha = new FakePatronTypeKoha(new PatronCategory("GOLD", existing, 0m, IsStaff: false));

        var result = await ExecuteAsync(koha, Request(name: name));

        Assert.Equal("patron_types.name_taken", result.Error!.Definition.Code);
        Assert.Equal(["categories"], koha.Calls);
    }

    [Theory]
    [InlineData("3-book patrons")]
    [InlineData("3 book patron")]
    [InlineData("3-book  patron")]
    [InlineData("Gold")]
    public async Task Behavior_004_08_accepts_a_name_that_differs_otherwise(string name)
    {
        var koha = new FakePatronTypeKoha(
            new PatronCategory("ADULT", "Adult", 0m, IsStaff: false),
            new PatronCategory("BOOK3", "3-book patron", 0m, IsStaff: false));

        var result = await ExecuteAsync(koha, Request(name: name));

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Behavior_004_08_does_not_count_a_staff_category_with_the_same_name()
    {
        var koha = new FakePatronTypeKoha(new PatronCategory("S", "Staff", 0m, IsStaff: true));

        var result = await ExecuteAsync(koha, Request(name: "Staff"));

        Assert.True(result.IsSuccess);
        Assert.Equal("STAFF", result.Value.Id);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task Behavior_004_08_counts_the_code_of_a_category_without_a_name_as_its_name(string? missing)
    {
        var koha = new FakePatronTypeKoha(new PatronCategory("GOLD", missing, 0m, IsStaff: false));

        var result = await ExecuteAsync(koha, Request(name: "gold"));

        Assert.Equal("patron_types.name_taken", result.Error!.Definition.Code);
        Assert.Equal(["categories"], koha.Calls);
    }

    public static TheoryData<string, string[], string> Codes => new()
    {
        { "3-book patron", [], "3BOOKPATRO" },
        { "Gold", [], "GOLD" },
        { "gold", [], "GOLD" },
        { "会员", [], "TYPE" },
        { "- - -", [], "TYPE" },
        { "Ünïcødé 2", [], "NCD2" },
        { "a1b2c3d4e5f6", [], "A1B2C3D4E5" },
        { "Adult (12 months)", [], "ADULT12MON" },
        { "Gold", ["GOLD"], "GOLD2" },
        { "Gold", ["gold", "GOLD2"], "GOLD3" },
        { "Gold", ["Gold", "gOLD2", "GoLd3"], "GOLD4" },
        { "3-book patron", ["3BOOKPATRO"], "3BOOKPATR2" },
        { "3-book patron", ["3bookpatro"], "3BOOKPATR2" },
        { "会员", ["TYPE"], "TYPE2" },
        { "Gold", ["GOLD2", "SILVER"], "GOLD" },
        { "Gold", ["GOLDEN", "OLD"], "GOLD" },
        { "Gold", ["GOLD", "GOLD2", "GOLD3", "GOLD4", "GOLD5", "GOLD6", "GOLD7", "GOLD8", "GOLD9"], "GOLD10" },
        {
            "3-book patron",
            ["3BOOKPATRO", "3BOOKPATR2", "3BOOKPATR3", "3BOOKPATR4", "3BOOKPATR5", "3BOOKPATR6", "3BOOKPATR7", "3BOOKPATR8", "3BOOKPATR9"],
            "3BOOKPAT10"
        },
    };

    [Theory]
    [MemberData(nameof(Codes))]
    public async Task Behavior_004_09_derives_the_code_from_the_name_and_the_codes_that_koha_holds(
        string name,
        string[] existing,
        string expected)
    {
        var koha = new FakePatronTypeKoha([.. existing.Select(code => new PatronCategory(code, $"Type {code}", 0m, IsStaff: false))]);

        var result = await ExecuteAsync(koha, Request(name: name));

        Assert.True(result.IsSuccess);
        Assert.Equal(expected, result.Value.Id);
        Assert.Equal(["categories", $"create {expected}", $"set {expected}"], koha.Calls);
    }

    [Fact]
    public async Task Behavior_004_09_cuts_the_first_code_so_that_a_three_digit_number_still_fits_in_10_characters()
    {
        var taken = new List<string> { "3BOOKPATRO" };
        taken.AddRange(Enumerable.Range(2, 8).Select(number => $"3BOOKPATR{number}"));
        taken.AddRange(Enumerable.Range(10, 90).Select(number => $"3BOOKPAT{number}"));
        var koha = new FakePatronTypeKoha([.. taken.Select(code => new PatronCategory(code, $"Type {code}", 0m, IsStaff: false))]);

        var result = await ExecuteAsync(koha, Request(name: "3-book patron"));

        Assert.Equal("3BOOKPA100", result.Value!.Id);
    }

    [Fact]
    public async Task Behavior_004_09_counts_the_code_of_a_staff_category_as_taken()
    {
        var koha = new FakePatronTypeKoha(new PatronCategory("GOLD", "Staff", 0m, IsStaff: true));

        var result = await ExecuteAsync(koha, Request(name: "Gold"));

        Assert.Equal("GOLD2", result.Value!.Id);
    }

    [Fact]
    public async Task Behavior_004_10_a_failure_of_the_create_reaches_the_caller_and_the_rules_are_not_sent()
    {
        var koha = new FakePatronTypeKoha { CreateFailure = KohaFailure.Unavailable() };

        await Assert.ThrowsAsync<KohaFailedException>(() => ExecuteAsync(koha, Request(name: "Gold")));

        Assert.Equal(["categories", "create GOLD"], koha.Calls);
    }

    [Fact]
    public async Task Behavior_004_10_a_failure_of_the_rules_after_the_create_reaches_the_caller()
    {
        var koha = new FakePatronTypeKoha { SetFailure = KohaFailure.Unavailable() };

        await Assert.ThrowsAsync<KohaFailedException>(() => ExecuteAsync(koha, Request(name: "Gold")));

        Assert.Equal(["categories", "create GOLD", "set GOLD"], koha.Calls);
    }

    private static Task<ApplicationResult<PatronTypeResponse>> ExecuteAsync(FakePatronTypeKoha koha, AddPatronTypeRequest request) =>
        new AddPatronTypeUseCase(koha, koha, koha, LibraryCalendars.On()).ExecuteAsync(request, TestContext.Current.CancellationToken);

    private static AddPatronTypeRequest Request(
        string? name = "3-book patron",
        string? bookLimit = "3",
        string? enrolmentFee = "30",
        string? membershipMonths = "12",
        string? loanDays = "21",
        string? renewals = "2",
        string? renewalDays = "14",
        string? finePerDay = "0.5",
        string? reservationsAllowed = "5",
        string? pickupDays = "3",
        string? deposit = "50") =>
        new(
            name,
            Numbers.Read(bookLimit),
            Numbers.Read(enrolmentFee),
            Numbers.Read(membershipMonths),
            Numbers.Read(loanDays),
            Numbers.Read(renewals),
            Numbers.Read(renewalDays),
            Numbers.Read(finePerDay),
            Numbers.Read(reservationsAllowed),
            Numbers.Read(pickupDays),
            Numbers.Read(deposit));

    private static AddPatronTypeRequest RequestWithout(PatronTypeField field) => field switch
    {
        PatronTypeField.Name => Request(name: null),
        PatronTypeField.BookLimit => Request(bookLimit: null),
        PatronTypeField.EnrolmentFee => Request(enrolmentFee: null),
        PatronTypeField.MembershipMonths => Request(membershipMonths: null),
        PatronTypeField.LoanDays => Request(loanDays: null),
        PatronTypeField.Renewals => Request(renewals: null),
        PatronTypeField.RenewalDays => Request(renewalDays: null),
        PatronTypeField.FinePerDay => Request(finePerDay: null),
        PatronTypeField.ReservationsAllowed => Request(reservationsAllowed: null),
        PatronTypeField.PickupDays => Request(pickupDays: null),
        PatronTypeField.Deposit => Request(deposit: null),
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
    };
}
