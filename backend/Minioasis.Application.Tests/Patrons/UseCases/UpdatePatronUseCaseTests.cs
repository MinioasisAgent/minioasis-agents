using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Requests;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Patrons.UseCases;

public sealed class UpdatePatronUseCaseTests
{
    private static readonly PatronCategory FreeType = new("M3", "3-book patron", 0m, IsStaff: false);
    private static readonly PatronCategory StaffType = new("STAFF", "Staff", 0m, IsStaff: true);

    private readonly FakeListPatronCategoriesGateway categories = new(FreeType, StaffType);
    private FakeUpdatePatronGateway patrons = Gateway(Stored("M3", "BRANCH2"));

    [Fact]
    public async Task Rule_009_5_changes_the_patron_with_the_checked_fields_and_the_patrons_current_library()
    {
        var result = await ExecuteAsync("42", PatronRequests.Valid());

        Assert.True(result.IsSuccess);
        Assert.Equal(new UpdatePatronResponse("42"), result.Value);
        Assert.Equal(["read", "update"], patrons.Calls);
        Assert.Equal(42, patrons.ReadPatronId!.Value);
        Assert.Equal(42, patrons.UpdatedPatronId!.Value);
        Assert.Equal("BRANCH2", patrons.UpdatedStored!.LibraryCode);
        Assert.Equal("Mei Ling", patrons.UpdatedDetails!.FirstName);
        Assert.Equal("900101011234", patrons.UpdatedDetails.Ic);
        Assert.Equal(1, categories.Calls);
    }

    [Fact]
    public async Task Rule_028_4_sends_the_stored_record_back_to_the_gateway_as_it_was_read()
    {
        var stored = new StoredPatron(
            "M3",
            "BRANCH2",
            "2020-01-01",
            "2020-12-31",
            "FAMILY",
            [new PatronAttribute("IC", "OLD1"), new PatronAttribute("NEXT_TYPE", "M5 2021-01-01")]);
        patrons = Gateway(stored);

        var result = await ExecuteAsync("42", PatronRequests.Valid());

        Assert.True(result.IsSuccess);
        Assert.Same(stored, patrons.UpdatedStored);
    }

    [Theory]
    [InlineData("NOPE")]
    [InlineData("STAFF")]
    [InlineData(null)]
    public async Task Rule_028_4_ignores_a_patron_type_in_the_request(string? patronType)
    {
        var result = await ExecuteAsync(
            "42",
            PatronRequests.With(nameof(AddPatronRequest.PatronTypeId), patronType is null ? SubmittedField.Absent : SubmittedField.Of(patronType)));

        Assert.True(result.IsSuccess);
        Assert.Equal("M3", patrons.UpdatedStored!.CategoryCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("01")]
    [InlineData("abc")]
    [InlineData("2147483648")]
    public async Task Rule_009_1_refuses_an_invalid_identifier_without_calling_koha(string? id)
    {
        var result = await ExecuteAsync(id, PatronRequests.Valid());

        AssertFailure(result, PatronErrorDefinitions.InvalidIdentifier);
        AssertNoKohaCall();
    }

    [Fact]
    public async Task Rule_009_1_checks_the_identifier_before_the_body()
    {
        var result = await ExecuteAsync("abc", AddPatronRequest.Malformed);

        AssertFailure(result, PatronErrorDefinitions.InvalidIdentifier);
    }

    [Fact]
    public async Task Rule_009_2_refuses_a_malformed_body_without_calling_koha()
    {
        var result = await ExecuteAsync("42", AddPatronRequest.Malformed);

        AssertFailure(result, PatronErrorDefinitions.InvalidRequest);
        AssertNoKohaCall();
    }

    [Fact]
    public async Task Rule_009_2_validates_the_body_as_an_add_request_without_calling_koha()
    {
        var result = await ExecuteAsync("42", PatronRequests.With(nameof(AddPatronRequest.Ic), SubmittedField.Absent));

        AssertFailure(result, PatronErrorDefinitions.InvalidIc);
        AssertNoKohaCall();
    }

    [Fact]
    public async Task Rule_009_4_a_patron_that_koha_does_not_have_is_not_found_and_nothing_is_written()
    {
        patrons = Gateway(null);

        var result = await ExecuteAsync("42", PatronRequests.Valid());

        AssertFailure(result, PatronErrorDefinitions.NotFound);
        Assert.Equal("42", result.Error.Metadata["id"]);
        Assert.Equal(["read"], patrons.Calls);
    }

    [Fact]
    public async Task Rule_009_4_a_patron_of_a_staff_category_is_not_found_and_nothing_is_written()
    {
        patrons = Gateway(Stored("STAFF", "BRANCH2"));

        var result = await ExecuteAsync("42", PatronRequests.Valid());

        AssertFailure(result, PatronErrorDefinitions.NotFound);
        Assert.Equal("42", result.Error.Metadata["id"]);
        Assert.Equal(["read"], patrons.Calls);
    }

    [Fact]
    public async Task Rule_009_4_a_patron_of_a_category_that_is_not_listed_is_changed()
    {
        patrons = Gateway(Stored("OLDTYPE", "BRANCH2"));

        var result = await ExecuteAsync("42", PatronRequests.Valid());

        Assert.True(result.IsSuccess);
        Assert.Equal(["read", "update"], patrons.Calls);
    }

    [Theory]
    [InlineData(UpdatePatronOutcome.IcAlreadyRegistered, "patrons.ic_already_registered")]
    [InlineData(UpdatePatronOutcome.NotFound, "patrons.not_found")]
    public async Task Rule_009_7_each_outcome_of_the_change_gives_its_error(UpdatePatronOutcome outcome, string code)
    {
        patrons = Gateway(Stored("M3", "BRANCH2"), outcome);

        var result = await ExecuteAsync("42", PatronRequests.Valid());

        Assert.Equal(code, result.Error!.Definition.Code);
        Assert.Equal("patrons.update", result.Error.Operation);
        Assert.Equal(["read", "update"], patrons.Calls);
    }

    [Fact]
    public async Task Rule_009_7_an_ic_already_registered_is_a_conflict()
    {
        patrons = Gateway(Stored("M3", "BRANCH2"), UpdatePatronOutcome.IcAlreadyRegistered);

        var result = await ExecuteAsync("42", PatronRequests.Valid());

        Assert.Equal(ApplicationErrorCategory.Conflict, result.Error!.Definition.Category);
    }

    private Task<ApplicationResult<UpdatePatronResponse>> ExecuteAsync(string? id, AddPatronRequest fields) =>
        new UpdatePatronUseCase(categories, patrons)
            .ExecuteAsync(new UpdatePatronRequest(id, fields), TestContext.Current.CancellationToken);

    private void AssertNoKohaCall()
    {
        Assert.Equal(0, categories.Calls);
        Assert.Empty(patrons.Calls);
    }

    private static void AssertFailure(ApplicationResult<UpdatePatronResponse> result, ApplicationErrorDefinition definition)
    {
        Assert.False(result.IsSuccess);
        Assert.Same(definition, result.Error.Definition);
        Assert.Equal("patrons.update", result.Error.Operation);
    }

    private static StoredPatron Stored(string categoryCode, string libraryCode) =>
        new StoredPatron(categoryCode, libraryCode, "2026-12-04", "2027-12-03", null, []);

    private static FakeUpdatePatronGateway Gateway(
        StoredPatron? read,
        UpdatePatronOutcome write = UpdatePatronOutcome.Updated) => new(read, write);
}
