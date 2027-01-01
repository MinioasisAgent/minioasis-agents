using Minioasis.Application.Memberships.Models;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Fines.TestDoubles;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Patrons.UseCases;

public sealed class AddPatronUseCaseTests
{
    private static readonly PatronCategory FreeType = new("M3", "3-book patron", 0m, IsStaff: false, MembershipMonths: 12);
    private static readonly PatronCategory PaidType = new("M5", "5-book patron", 30m, IsStaff: false, MembershipMonths: 12);
    private static readonly PatronCategory MonthlyType = new("M1", "Monthly patron", 0m, IsStaff: false, MembershipMonths: 1);
    private static readonly PatronCategory DepositType = new("M8", "8-book patron", 30m, IsStaff: false, MembershipMonths: 12, Deposit: 50);
    private static readonly PatronCategory StaffType = new("STAFF", "Staff", 0m, IsStaff: true, MembershipMonths: 12);

    private FakeListPatronCategoriesGateway categories = new(FreeType, PaidType, MonthlyType, DepositType, StaffType);
    private FakeAddPatronGateway patrons = new(Added(42, "1043", "Mei Ling", "Tan"));

    /// <summary>The account of the new patron, which holds the charge of 30.00 that Koha creates for the type M5.</summary>
    private readonly FakePatronAccountGateway accounts = new() { OwedCharges = [FakePatronAccountGateway.ChargeOf("ACCOUNT", 30m, 30m, id: 7)] };

    [Fact]
    public async Task Behavior_01_adds_a_patron_of_a_type_without_a_fee_and_answers_with_the_patron()
    {
        var result = await ExecuteAsync(PatronRequests.Valid());

        Assert.True(result.IsSuccess);
        Assert.Equal(new AddPatronResponse("42", "1043", "Mei Ling", "Tan", 0m, EnrolmentFeePayment.None, 0m, null), result.Value);
        Assert.Equal(["add"], patrons.Calls);
        Assert.Equal("Mei Ling", patrons.LastPatron!.Details.FirstName);
        Assert.Equal("900101011234", patrons.LastPatron.Details.IdNumber);
    }

    [Theory]
    [InlineData("M1", "2027-01-10")]
    [InlineData("M3", "2027-12-11")]
    public async Task Rule_028_1_sends_today_and_the_expiration_date_of_the_patron_types_length(string patronType, string expiryDate)
    {
        var result = await ExecuteAsync(WithPatronType(patronType));

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new PatronMembership(LibraryCalendars.Today, DateOnly.Parse(expiryDate, System.Globalization.CultureInfo.InvariantCulture)),
            patrons.LastMembership);
    }

    [Theory]
    [InlineData("M5", 30)]
    [InlineData("M3", 0)]
    public async Task Rule_029_11_sends_the_patron_type_and_its_fee_today_as_the_fee_paid(string patronType, int fee)
    {
        await ExecuteAsync(WithPatronType(patronType));

        Assert.Equal(new PaidFee(patronType, fee), patrons.LastPaidFee);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(2)]
    [InlineData(6)]
    [InlineData(24)]
    public async Task Rule_028_2_refuses_a_patron_type_whose_length_is_neither_1_nor_12_months_and_writes_nothing(int? months)
    {
        categories = new FakeListPatronCategoriesGateway(new PatronCategory("M3", "3-book patron", 0m, IsStaff: false, MembershipMonths: months));

        var result = await ExecuteAsync(PatronRequests.Valid());

        AssertFailure(result, PatronErrorDefinitions.UnusableMembershipLength);
        Assert.Empty(result.Error!.Metadata);
        Assert.Empty(patrons.Calls);
    }

    [Fact]
    public async Task Behavior_08_takes_the_names_from_the_answer_of_the_create()
    {
        patrons = new FakeAddPatronGateway(Added(42, "1043", "Mei Ling", "TAN"));

        var result = await ExecuteAsync(PatronRequests.Valid());

        Assert.Equal("TAN", result.Value!.LastName);
    }

    [Fact]
    public async Task Behavior_26_sends_no_payment_when_the_fee_of_the_patron_type_is_0()
    {
        var result = await ExecuteAsync(PatronRequests.Valid());

        Assert.Equal(EnrolmentFeePayment.None, result.Value!.EnrolmentFeePayment);
        Assert.Equal(0m, result.Value.EnrolmentFee);
        Assert.DoesNotContain("payment", patrons.Calls);
        Assert.Empty(accounts.Calls);
    }

    [Fact]
    public async Task Behavior_25_records_the_fee_of_the_patron_type_once_after_the_create()
    {
        var result = await ExecuteAsync(WithPatronType("M5"));

        Assert.True(result.IsSuccess);
        Assert.Equal(30m, result.Value.EnrolmentFee);
        Assert.Equal(EnrolmentFeePayment.Recorded, result.Value.EnrolmentFeePayment);
        Assert.Equal(["add", "payment"], patrons.Calls);
        Assert.Equal(42, patrons.PaymentPatronId!.Value);
        Assert.Equal(30m, patrons.PaymentAmount);
        Assert.Equal([7], patrons.PaidChargeIds);
    }

    [Fact]
    public async Task Behavior_27_answers_with_the_patron_when_the_payment_is_not_confirmed()
    {
        patrons = new FakeAddPatronGateway(Added(42, "1043", "Mei Ling", "Tan"), EnrolmentFeePayment.NotConfirmed);

        var result = await ExecuteAsync(WithPatronType("M5"));

        Assert.True(result.IsSuccess);
        Assert.Equal(new AddPatronResponse("42", "1043", "Mei Ling", "Tan", 30m, EnrolmentFeePayment.NotConfirmed, 0m, MoneyStep.Payment), result.Value);
        Assert.Equal(["add", "payment"], patrons.Calls);
    }

    [Fact]
    public async Task Brief_060_rule_2_the_deposit_is_charged_and_one_payment_names_it_and_the_fee()
    {
        var calls = new List<string>();
        patrons = new FakeAddPatronGateway(Added(42, "1043", "Mei Ling", "Tan"), log: calls);
        var account = AccountWithDeposit(calls);

        var result = await ExecuteAsync(WithPatronType("M8"), account);

        Assert.Equal(new AddPatronResponse("42", "1043", "Mei Ling", "Tan", 30m, EnrolmentFeePayment.Recorded, 50m, null), result.Value);
        Assert.Equal(["add", "add charge", "owed", "payment"], calls);
        Assert.Equal([("DEPOSIT", 50m, null)], account.Added);
        Assert.Equal(80m, patrons.PaymentAmount);
        Assert.Equal([7, 8], patrons.PaidChargeIds);
    }

    [Fact]
    public async Task Brief_060_rule_2_a_deposit_without_a_fee_is_charged_and_paid()
    {
        categories = new FakeListPatronCategoriesGateway(DepositType with
        {
            EnrolmentFee = 0m
        });
        var account = new FakePatronAccountGateway { OwedCharges = [FakePatronAccountGateway.ChargeOf("DEPOSIT", 50m, 50m, id: 8)] };

        var result = await ExecuteAsync(WithPatronType("M8"), account);

        Assert.Equal((EnrolmentFeePayment.Recorded, null), (result.Value!.EnrolmentFeePayment, result.Value.StoppedAt));
        Assert.Equal((50m, 8), (patrons.PaymentAmount, Assert.Single(patrons.PaidChargeIds!)));
    }

    [Theory]
    [InlineData("add charge", MoneyStep.Deposit)]
    [InlineData("owed", MoneyStep.Payment)]
    public async Task Brief_060_part_5_after_a_failure_the_patron_is_added_the_answer_names_the_step_and_nothing_more_is_written(
        string failed,
        MoneyStep stoppedAt)
    {
        var account = AccountWithDeposit();
        account.Failures[failed] = KohaFailure.Unavailable();

        var result = await ExecuteAsync(WithPatronType("M8"), account);

        Assert.Equal(new AddPatronResponse("42", "1043", "Mei Ling", "Tan", 30m, EnrolmentFeePayment.NotConfirmed, 50m, stoppedAt), result.Value);
        Assert.Equal(["add"], patrons.Calls);
    }

    [Fact]
    public async Task Behavior_04_refuses_an_invalid_field_without_calling_koha()
    {
        var result = await ExecuteAsync(PatronRequests.With(nameof(AddPatronRequest.Mobile), null));

        AssertFailure(result, PatronErrorDefinitions.InvalidMobile);
        AssertNoKohaCall();
    }

    [Fact]
    public async Task Behavior_05_refuses_an_unknown_patron_type_with_an_invalid_gender_as_invalid_gender_without_calling_koha()
    {
        var request = WithPatronType("NOPE") with
        {
            Gender = "x"
        };

        var result = await ExecuteAsync(request);

        AssertFailure(result, PatronErrorDefinitions.InvalidGender);
        AssertNoKohaCall();
    }

    [Fact]
    public async Task Behavior_06_finds_a_patron_type_with_white_space_around_it_in_the_list()
    {
        var result = await ExecuteAsync(WithPatronType("  M5 "));

        Assert.True(result.IsSuccess);
        Assert.Equal("M5", patrons.LastPatron!.PatronTypeId);
        Assert.Equal(30m, result.Value.EnrolmentFee);
    }

    [Theory]
    [InlineData("NOPE")]
    [InlineData("m3")]
    [InlineData("M")]
    public async Task Behavior_07_refuses_a_patron_type_that_is_not_in_the_list(string patronType)
    {
        var result = await ExecuteAsync(WithPatronType(patronType));

        AssertFailure(result, PatronErrorDefinitions.InvalidPatronType);
        Assert.Equal(1, categories.Calls);
        Assert.Empty(patrons.Calls);
    }

    [Fact]
    public async Task Behavior_13_refuses_the_code_of_a_staff_category_as_the_patron_type()
    {
        var result = await ExecuteAsync(WithPatronType("STAFF"));

        AssertFailure(result, PatronErrorDefinitions.InvalidPatronType);
        Assert.Empty(patrons.Calls);
    }

    public static TheoryData<AddPatronOutcome, string> CreateFailures => new()
    {
        { AddPatronOutcome.IdNumberAlreadyRegistered, "patrons.id_number_already_registered" },
    };

    [Theory]
    [MemberData(nameof(CreateFailures))]
    public async Task Behavior_08_and_27_each_outcome_of_the_create_gives_its_error_and_no_payment_is_sent(
        AddPatronOutcome outcome,
        string code)
    {
        patrons = new FakeAddPatronGateway(AddPatronGatewayResult.Failed(outcome));

        var result = await ExecuteAsync(WithPatronType("M5"));

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Empty(result.Error.Metadata);
        Assert.Equal(["add"], patrons.Calls);
    }

    [Fact]
    public async Task Behavior_09_a_duplicate_id_number_is_a_conflict()
    {
        patrons = new FakeAddPatronGateway(AddPatronGatewayResult.Failed(AddPatronOutcome.IdNumberAlreadyRegistered));

        var result = await ExecuteAsync(PatronRequests.Valid());

        Assert.Same(PatronErrorDefinitions.IdNumberAlreadyRegistered, result.Error!.Definition);
        Assert.Equal(ApplicationErrorCategory.Conflict, result.Error.Definition.Category);
    }

    private static FakePatronAccountGateway AccountWithDeposit(List<string>? log = null) =>
        new(log)
        {
            OwedCharges = [FakePatronAccountGateway.ChargeOf("ACCOUNT", 30m, 30m, id: 7), FakePatronAccountGateway.ChargeOf("DEPOSIT", 50m, 50m, id: 8)],
        };

    private Task<ApplicationResult<AddPatronResponse>> ExecuteAsync(AddPatronRequest request, FakePatronAccountGateway? account = null) =>
        new AddPatronUseCase(categories, patrons, account ?? accounts, LibraryCalendars.On()).ExecuteAsync(request, TestContext.Current.CancellationToken);

    private void AssertNoKohaCall()
    {
        Assert.Equal(0, categories.Calls);
        Assert.Empty(patrons.Calls);
    }

    private static void AssertFailure(ApplicationResult<AddPatronResponse> result, ApplicationErrorDefinition definition)
    {
        Assert.False(result.IsSuccess);
        Assert.Same(definition, result.Error.Definition);
    }

    private static AddPatronRequest WithPatronType(string code) =>
        PatronRequests.With(nameof(AddPatronRequest.PatronTypeId), code);

    private static AddPatronGatewayResult Added(int id, string cardNumber, string firstName, string lastName)
    {
        Assert.True(PatronId.TryCreate(id, out var patronId));
        return AddPatronGatewayResult.Added(new AddedPatron(patronId, cardNumber, firstName, lastName));
    }
}
