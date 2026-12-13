using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Requests;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Patrons.UseCases;

public sealed class AddPatronUseCaseTests
{
    private static readonly PatronCategory FreeType = new("M3", "3-book patron", 0m, IsStaff: false, MembershipMonths: 12);
    private static readonly PatronCategory PaidType = new("M5", "5-book patron", 30m, IsStaff: false, MembershipMonths: 12);
    private static readonly PatronCategory MonthlyType = new("M1", "Monthly patron", 0m, IsStaff: false, MembershipMonths: 1);
    private static readonly PatronCategory StaffType = new("STAFF", "Staff", 0m, IsStaff: true, MembershipMonths: 12);

    private FakeListPatronCategoriesGateway categories = new(FreeType, PaidType, MonthlyType, StaffType);
    private FakeAddPatronGateway patrons = new(Added(42, "1043", "Mei Ling", "Tan"));

    [Fact]
    public async Task Behavior_01_adds_a_patron_of_a_type_without_a_fee_and_answers_with_the_patron()
    {
        var result = await ExecuteAsync(PatronRequests.Valid());

        Assert.True(result.IsSuccess);
        Assert.Equal(new AddPatronResponse("42", "1043", "Mei Ling", "Tan", 0m, EnrolmentFeePayment.None, 0m), result.Value);
        Assert.Equal(["add"], patrons.Calls);
        Assert.Equal("Mei Ling", patrons.LastPatron!.Details.FirstName);
        Assert.Equal("900101011234", patrons.LastPatron.Details.Ic);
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
    }

    [Fact]
    public async Task Behavior_27_answers_with_the_patron_when_the_payment_is_not_confirmed()
    {
        patrons = new FakeAddPatronGateway(Added(42, "1043", "Mei Ling", "Tan"), EnrolmentFeePayment.NotConfirmed);

        var result = await ExecuteAsync(WithPatronType("M5"));

        Assert.True(result.IsSuccess);
        Assert.Equal(new AddPatronResponse("42", "1043", "Mei Ling", "Tan", 30m, EnrolmentFeePayment.NotConfirmed, 0m), result.Value);
        Assert.Equal(["add", "payment"], patrons.Calls);
    }

    [Fact]
    public async Task Behavior_04_refuses_an_invalid_field_without_calling_koha()
    {
        var result = await ExecuteAsync(PatronRequests.With(nameof(AddPatronRequest.Mobile), SubmittedField.Absent));

        AssertFailure(result, PatronErrorDefinitions.InvalidMobile);
        AssertNoKohaCall();
    }

    [Fact]
    public async Task Behavior_05_refuses_an_unknown_patron_type_with_an_invalid_gender_as_invalid_gender_without_calling_koha()
    {
        var request = WithPatronType("NOPE") with
        {
            Gender = SubmittedField.Of("x")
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

    public static TheoryData<ListOutcome, string> ListFailures => new()
    {
        { ListOutcome.AuthenticationFailed, "koha.authentication_failed" },
        { ListOutcome.InvalidResponse, "koha.invalid_response" },
        { ListOutcome.Unavailable, "koha.unavailable" },
    };

    [Theory]
    [MemberData(nameof(ListFailures))]
    public async Task Behavior_12_a_failure_of_the_patron_types_gives_its_error_and_nothing_is_created(ListOutcome outcome, string code)
    {
        categories = new FakeListPatronCategoriesGateway(ListGatewayResult<PatronCategory>.Failed(outcome));

        var result = await ExecuteAsync(PatronRequests.Valid());

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("patrons.add", result.Error.Operation);
        Assert.Empty(patrons.Calls);
    }

    public static TheoryData<AddPatronOutcome, string> CreateFailures => new()
    {
        { AddPatronOutcome.IcAlreadyRegistered, "patrons.ic_already_registered" },
        { AddPatronOutcome.AuthenticationFailed, "koha.authentication_failed" },
        { AddPatronOutcome.InvalidResponse, "koha.invalid_response" },
        { AddPatronOutcome.Unavailable, "koha.unavailable" },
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
        Assert.Equal("patrons.add", result.Error.Operation);
        Assert.Empty(result.Error.Metadata);
        Assert.Equal(["add"], patrons.Calls);
    }

    [Fact]
    public async Task Behavior_09_a_duplicate_ic_is_a_conflict()
    {
        patrons = new FakeAddPatronGateway(AddPatronGatewayResult.Failed(AddPatronOutcome.IcAlreadyRegistered));

        var result = await ExecuteAsync(PatronRequests.Valid());

        Assert.Same(PatronErrorDefinitions.IcAlreadyRegistered, result.Error!.Definition);
        Assert.Equal(ApplicationErrorCategory.Conflict, result.Error.Definition.Category);
    }

    private Task<ApplicationResult<AddPatronResponse>> ExecuteAsync(AddPatronRequest request) =>
        new AddPatronUseCase(categories, patrons, LibraryCalendars.On()).ExecuteAsync(request, TestContext.Current.CancellationToken);

    private void AssertNoKohaCall()
    {
        Assert.Equal(0, categories.Calls);
        Assert.Empty(patrons.Calls);
    }

    private static void AssertFailure(ApplicationResult<AddPatronResponse> result, ApplicationErrorDefinition definition)
    {
        Assert.False(result.IsSuccess);
        Assert.Same(definition, result.Error.Definition);
        Assert.Equal("patrons.add", result.Error.Operation);
    }

    private static AddPatronRequest WithPatronType(string code) =>
        PatronRequests.With(nameof(AddPatronRequest.PatronTypeId), SubmittedField.Of(code));

    private static AddPatronGatewayResult Added(int id, string cardNumber, string firstName, string lastName)
    {
        Assert.True(PatronId.TryCreate(id, out var patronId));
        return AddPatronGatewayResult.Added(new AddedPatron(patronId, cardNumber, firstName, lastName));
    }
}
