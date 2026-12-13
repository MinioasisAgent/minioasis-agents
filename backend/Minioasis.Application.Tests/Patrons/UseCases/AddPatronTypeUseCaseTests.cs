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
        Assert.Equal(new PatronTypeResponse("3BOOKPATRO", "3-book patron", 10.5m, 12, 3, 21, 2, 14, 0.5m, 5, 3, new DateOnly(2027, 12, 11), 50), result.Value);
        Assert.Equal(["categories", "create 3BOOKPATRO", "set 3BOOKPATRO"], koha.Calls);
        Assert.Equal("3-book patron", koha.CreatedType!.Name);
        Assert.Equal(10.5m, koha.CreatedType.EnrolmentFee);
        Assert.Equal(12, koha.CreatedType.MembershipMonths);
        Assert.Equal(50, koha.CreatedType.Deposit);
        Assert.Same(koha.CreatedType.Limits, koha.SetLimits);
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
        Assert.Equal("patron_types.add", result.Error.Operation);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Behavior_004_05_answers_a_malformed_body_with_invalid_request_and_does_not_call_koha()
    {
        var koha = new FakePatronTypeKoha();

        var result = await ExecuteAsync(koha, AddPatronTypeRequest.Malformed);

        Assert.Equal("patron_types.invalid_request", result.Error!.Definition.Code);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Behavior_004_06_names_the_earlier_field_when_two_are_not_valid()
    {
        var koha = new FakePatronTypeKoha();

        var result = await ExecuteAsync(koha, Request(bookLimit: "0", loanDays: "0"));

        Assert.Equal("patron_types.invalid_book_limit", result.Error!.Definition.Code);
    }

    [Theory]
    [InlineData("Gold", "Gold")]
    [InlineData("Gold", "gOLD")]
    [InlineData("Gold", "  Gold  ")]
    [InlineData("  Gold ", "Gold")]
    public async Task Behavior_004_08_answers_409_for_a_name_that_a_patron_type_already_has_and_sends_nothing_after_the_read(
        string existing,
        string name)
    {
        var koha = new FakePatronTypeKoha(new PatronCategory("GOLD", existing, 0m, IsStaff: false));

        var result = await ExecuteAsync(koha, Request(name: name));

        Assert.Equal("patron_types.name_taken", result.Error!.Definition.Code);
        Assert.Equal("patron_types.add", result.Error.Operation);
        Assert.Equal(["categories"], koha.Calls);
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
        { "会员", [], "TYPE" },
        { "Gold", ["GOLD"], "GOLD2" },
        { "Gold", ["gold", "GOLD2"], "GOLD3" },
        { "3-book patron", ["3BOOKPATRO"], "3BOOKPATR2" },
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
    public async Task Behavior_004_09_counts_the_code_of_a_staff_category_as_taken()
    {
        var koha = new FakePatronTypeKoha(new PatronCategory("GOLD", "Staff", 0m, IsStaff: true));

        var result = await ExecuteAsync(koha, Request(name: "Gold"));

        Assert.Equal("GOLD2", result.Value!.Id);
    }

    public static TheoryData<ListOutcome, string> ReadFailures => new()
    {
        { ListOutcome.AuthenticationFailed, KohaErrorDefinitions.AuthenticationFailed.Code },
        { ListOutcome.InvalidResponse, KohaErrorDefinitions.InvalidResponse.Code },
        { ListOutcome.Unavailable, KohaErrorDefinitions.Unavailable.Code },
    };

    [Theory]
    [MemberData(nameof(ReadFailures))]
    public async Task Behavior_004_10_a_failure_of_the_read_gives_its_error_and_neither_write_is_sent(ListOutcome outcome, string code)
    {
        var koha = new FakePatronTypeKoha { Categories = ListGatewayResult<PatronCategory>.Failed(outcome) };

        var result = await ExecuteAsync(koha, Request());

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("patron_types.add", result.Error.Operation);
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
    public async Task Behavior_004_10_a_failure_of_the_create_gives_its_error_and_the_rules_are_not_sent(
        PatronTypeWriteOutcome outcome,
        string code)
    {
        var koha = new FakePatronTypeKoha { Created = outcome };

        var result = await ExecuteAsync(koha, Request(name: "Gold"));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("patron_types.add", result.Error.Operation);
        Assert.Equal(["categories", "create GOLD"], koha.Calls);
    }

    [Theory]
    [MemberData(nameof(WriteFailures))]
    public async Task Behavior_004_10_a_failure_of_the_rules_after_the_create_gives_its_error(
        PatronTypeWriteOutcome outcome,
        string code)
    {
        var koha = new FakePatronTypeKoha { Set = outcome };

        var result = await ExecuteAsync(koha, Request(name: "Gold"));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("patron_types.add", result.Error.Operation);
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
        new(name, bookLimit, enrolmentFee, membershipMonths, loanDays, renewals, renewalDays, finePerDay, reservationsAllowed, pickupDays, deposit);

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
