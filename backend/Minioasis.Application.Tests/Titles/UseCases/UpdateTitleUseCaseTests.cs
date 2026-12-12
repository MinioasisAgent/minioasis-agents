using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Outcomes;
using Minioasis.Application.Shared.Requests;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Outcomes;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.Results;
using Minioasis.Application.Titles.UseCases;
using Xunit;

namespace Minioasis.Application.Tests.Titles.UseCases;

public sealed class UpdateTitleUseCaseTests
{
    [Fact]
    public async Task Reads_the_lists_and_the_record_saves_the_record_once_then_sets_each_copy_that_differs_in_order()
    {
        var record = new TitleRecord(new StoredTitle { MaterialTypeId = "MAG" }, "the record");
        var koha = new FakeTitleKoha
        {
            TitleRecordResult = TitleRecordGatewayResult.Found(record),
            CopyMaterialTypes = ListGatewayResult<CopyMaterialType>.Listed(
                [new(19, "MAG"), new(17, null), new(18, "BK"), new(20, "bk")]),
        };

        var result = await UpdateAsync(koha, "42", TitleRequests.Complete);

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(new TitleChangedResponse("42"), result.Value);
        Assert.Equal(
            [
                "listMaterialTypes", "listLanguages", "readTitleRecord", "findPublisher 聯經", "updateTitle", "listCopyMaterialTypes",
                "setCopyMaterialType 17 BK", "setCopyMaterialType 19 BK", "setCopyMaterialType 20 BK",
            ],
            koha.Calls);
        Assert.Equal(42, koha.RequestedTitleId!.Value);
        Assert.Same(record, koha.UpdatedRecord);
        Assert.Equal(("光之書", "9789570812345", "paperback"), (koha.SentTitle!.Title, koha.SentTitle.Isbn, koha.SentTitle.Binding));
    }

    [Fact]
    public async Task Rule_4_a_save_with_an_unchanged_material_type_still_sets_every_copy_that_differs()
    {
        var koha = new FakeTitleKoha
        {
            CopyMaterialTypes = ListGatewayResult<CopyMaterialType>.Listed([new(17, "BK"), new(18, "MAG")]),
        };

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal);

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal("setCopyMaterialType 18 BK", Assert.Single(koha.Calls, call => call.StartsWith("setCopy", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData(UpdateTitleOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(UpdateTitleOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(UpdateTitleOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_4_a_failed_copy_stops_the_copies_that_remain_and_is_returned(UpdateTitleOutcome outcome, string code)
    {
        var koha = new FakeTitleKoha
        {
            CopyMaterialTypes = ListGatewayResult<CopyMaterialType>.Listed([new(17, "MAG"), new(18, "MAG"), new(19, "MAG")]),
        }.ThenSetCopyMaterialType(UpdateTitleOutcome.Updated, outcome);

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal);

        AssertError(result, code);
        Assert.Equal(
            ["setCopyMaterialType 17 BK", "setCopyMaterialType 18 BK"],
            koha.Calls.Where(call => call.StartsWith("setCopy", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_4_a_failed_read_of_the_copies_after_the_save_is_returned(ListOutcome outcome, string code)
    {
        var koha = new FakeTitleKoha { CopyMaterialTypes = ListGatewayResult<CopyMaterialType>.Failed(outcome) };

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal);

        AssertError(result, code);
        Assert.Equal("listCopyMaterialTypes", koha.Calls[^1]);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("042")]
    [InlineData("x")]
    [InlineData("2147483648")]
    public async Task Rule_1_an_invalid_number_is_refused_without_calling_koha(string id)
    {
        var koha = new FakeTitleKoha();

        var result = await UpdateAsync(koha, id, AddTitleRequest.Malformed);

        AssertError(result, "titles.invalid_identifier");
        Assert.Empty(koha.Calls);
    }

    [Theory]
    [InlineData(true, " ", "titles.invalid_request")]
    [InlineData(false, " ", "titles.invalid_title")]
    public async Task Rule_2_an_invalid_body_is_refused_without_calling_koha(bool malformed, string title, string code)
    {
        var koha = new FakeTitleKoha();

        var result = await UpdateAsync(koha, "42", TitleRequests.Complete with
        {
            IsMalformed = malformed,
            Title = SubmittedField.Of(title)
        });

        AssertError(result, code);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rule_2_a_material_type_not_in_the_list_is_accepted_only_when_the_record_holds_it()
    {
        var kept = new FakeTitleKoha { TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "OLD" }) };
        var other = new FakeTitleKoha { TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "OLD" }) };

        var accepted = await UpdateAsync(kept, "42", TitleRequests.Minimal with
        {
            MaterialTypeId = SubmittedField.Of("OLD")
        });
        var refused = await UpdateAsync(other, "42", TitleRequests.Minimal with
        {
            MaterialTypeId = SubmittedField.Of("NEW")
        });

        Assert.True(accepted.IsSuccess, accepted.Error?.Definition.Code);
        Assert.Equal("OLD", kept.SentTitle!.MaterialTypeId);
        AssertError(refused, "titles.invalid_material_type");
        Assert.DoesNotContain("updateTitle", other.Calls);
    }

    [Fact]
    public async Task Rule_2_a_language_not_in_the_list_is_accepted_only_when_the_record_holds_it()
    {
        var kept = new FakeTitleKoha { TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "BK", LanguageId = "tib" }) };
        var other = new FakeTitleKoha { TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "BK", LanguageId = "tib" }) };

        var accepted = await UpdateAsync(kept, "42", TitleRequests.Minimal with
        {
            LanguageId = SubmittedField.Of("tib")
        });
        var refused = await UpdateAsync(other, "42", TitleRequests.Minimal with
        {
            LanguageId = SubmittedField.Of("TIB")
        });

        Assert.True(accepted.IsSuccess, accepted.Error?.Definition.Code);
        Assert.Equal("tib", kept.SentTitle!.LanguageId);
        AssertError(refused, "titles.invalid_language");
        Assert.DoesNotContain("updateTitle", other.Calls);
    }

    [Fact]
    public async Task Rule_2_a_binding_not_in_the_list_is_accepted_only_when_the_record_holds_it()
    {
        var kept = new FakeTitleKoha { TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "BK", Binding = "softcover" }) };
        var other = new FakeTitleKoha { TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "BK", Binding = "softcover" }) };

        var accepted = await UpdateAsync(kept, "42", TitleRequests.Minimal with
        {
            Binding = SubmittedField.Of(" softcover ")
        });
        var refused = await UpdateAsync(other, "42", TitleRequests.Minimal with
        {
            Binding = SubmittedField.Of("leather")
        });

        Assert.True(accepted.IsSuccess, accepted.Error?.Definition.Code);
        Assert.Equal("softcover", kept.SentTitle!.Binding);
        AssertError(refused, "titles.invalid_binding");
        Assert.DoesNotContain("updateTitle", other.Calls);
    }

    [Fact]
    public async Task Rule_2_a_held_material_type_with_outer_white_space_is_kept_and_written_trimmed()
    {
        var koha = new FakeTitleKoha { TitleRecordResult = Record(new StoredTitle { MaterialTypeId = " OLD " }) };

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal with
        {
            MaterialTypeId = SubmittedField.Of("OLD")
        });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal("OLD", koha.SentTitle!.MaterialTypeId);
    }

    [Fact]
    public async Task Rule_2_a_held_language_with_outer_white_space_is_kept_and_written_trimmed()
    {
        var koha = new FakeTitleKoha { TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "BK", LanguageId = "tib " }) };

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal with
        {
            LanguageId = SubmittedField.Of("tib")
        });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal("tib", koha.SentTitle!.LanguageId);
    }

    [Fact]
    public async Task Rule_2_a_held_binding_with_outer_white_space_is_kept_and_written_trimmed()
    {
        var koha = new FakeTitleKoha { TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "BK", Binding = "leather " }) };

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal with
        {
            Binding = SubmittedField.Of("leather")
        });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal("leather", koha.SentTitle!.Binding);
    }

    [Fact]
    public async Task Rule_8_a_title_that_koha_does_not_have_is_not_found_with_its_number_and_nothing_is_written()
    {
        var koha = new FakeTitleKoha { TitleRecordResult = TitleRecordGatewayResult.Failed(GetTitleOutcome.NotFound) };

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal);

        AssertError(result, "titles.not_found");
        Assert.Equal(new Dictionary<string, string> { ["id"] = "42" }, result.Error!.Metadata);
        Assert.DoesNotContain("updateTitle", koha.Calls);
    }

    [Theory]
    [InlineData(GetTitleOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(GetTitleOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(GetTitleOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_8_a_failed_read_of_the_record_stops_before_the_write(GetTitleOutcome outcome, string code)
    {
        var koha = new FakeTitleKoha { TitleRecordResult = TitleRecordGatewayResult.Failed(outcome) };

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal);

        AssertError(result, code);
        Assert.Equal("readTitleRecord", koha.Calls[^1]);
    }

    [Theory]
    [InlineData(ListOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(ListOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(ListOutcome.Unavailable, "koha.unavailable")]
    public async Task A_failed_read_of_either_list_stops_before_the_record_is_read(ListOutcome outcome, string code)
    {
        var materialTypesDown = new FakeTitleKoha { MaterialTypes = ListGatewayResult<CatalogueValue>.Failed(outcome) };
        var languagesDown = new FakeTitleKoha { Languages = ListGatewayResult<CatalogueValue>.Failed(outcome) };

        AssertError(await UpdateAsync(materialTypesDown, "42", TitleRequests.Complete), code);
        AssertError(await UpdateAsync(languagesDown, "42", TitleRequests.Complete), code);
        Assert.Equal(["listMaterialTypes"], materialTypesDown.Calls);
        Assert.Equal(["listMaterialTypes", "listLanguages"], languagesDown.Calls);
    }

    [Theory]
    [InlineData(UpdateTitleOutcome.AuthenticationFailed, "koha.authentication_failed")]
    [InlineData(UpdateTitleOutcome.InvalidResponse, "koha.invalid_response")]
    [InlineData(UpdateTitleOutcome.Unavailable, "koha.unavailable")]
    public async Task Rule_8_a_failed_save_is_reported_never_sent_again_and_no_copy_is_changed(UpdateTitleOutcome outcome, string code)
    {
        var koha = new FakeTitleKoha
        {
            UpdateTitleResult = outcome,
            CopyMaterialTypes = ListGatewayResult<CopyMaterialType>.Listed([new(17, "MAG")]),
        };

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal);

        AssertError(result, code);
        Assert.Equal("updateTitle", koha.Calls[^1]);
        Assert.Single(koha.Calls, call => call == "updateTitle");
    }

    [Fact]
    public async Task Rule_026_5_a_publisher_in_another_letter_case_is_written_as_the_list_spells_it()
    {
        var koha = new FakeTitleKoha();

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal with
        {
            Publisher = SubmittedField.Of("linking PUBLISHING")
        });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Contains("findPublisher linking PUBLISHING", koha.Calls);
        Assert.Equal("Linking Publishing", koha.SentTitle!.Publisher);
    }

    [Fact]
    public async Task Rule_026_5_a_publisher_that_is_neither_in_the_list_nor_held_by_the_record_is_refused_without_a_write()
    {
        var koha = new FakeTitleKoha { TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "BK", Publisher = "Old Press" }) };

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal with
        {
            Publisher = SubmittedField.Of("New Press")
        });

        AssertError(result, "titles.invalid_publisher");
        Assert.DoesNotContain("updateTitle", koha.Calls);
    }

    [Theory]
    [InlineData("Old Press")]
    [InlineData(" Old Press ")]
    public async Task Rule_026_5_the_publisher_that_the_record_holds_now_is_kept_without_reading_the_list(string publisher)
    {
        var koha = new FakeTitleKoha { TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "BK", Publisher = " Old Press" }) };

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal with
        {
            Publisher = SubmittedField.Of(publisher)
        });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.DoesNotContain(koha.Calls, call => call.StartsWith("findPublisher", StringComparison.Ordinal));
        Assert.Equal("Old Press", koha.SentTitle!.Publisher);
    }

    [Fact]
    public async Task Rule_026_5_a_publisher_that_differs_from_the_held_one_only_in_letter_case_is_written_as_the_list_spells_it()
    {
        var koha = new FakeTitleKoha { TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "BK", Publisher = "LINKING PUBLISHING" }) };

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal with
        {
            Publisher = SubmittedField.Of("Linking Publishing")
        });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Contains("findPublisher Linking Publishing", koha.Calls);
        Assert.Equal("Linking Publishing", koha.SentTitle!.Publisher);
    }

    [Fact]
    public async Task Rule_026_5_a_failed_read_of_the_publisher_list_is_reported_without_a_write()
    {
        var koha = new FakeTitleKoha { CatalogueListFailure = ListOutcome.Unavailable };

        var result = await UpdateAsync(koha, "42", TitleRequests.Complete);

        AssertError(result, "koha.unavailable");
        Assert.DoesNotContain("updateTitle", koha.Calls);
    }

    private static TitleRecordGatewayResult Record(StoredTitle fields) =>
        TitleRecordGatewayResult.Found(new TitleRecord(fields, "the record"));

    private static Task<ApplicationResult<TitleChangedResponse>> UpdateAsync(FakeTitleKoha koha, string id, AddTitleRequest fields) =>
        new UpdateTitleUseCase(koha, koha, koha, koha).ExecuteAsync(new UpdateTitleRequest(id, fields), TestContext.Current.CancellationToken);

    private static void AssertError(ApplicationResult<TitleChangedResponse> result, string code)
    {
        Assert.False(result.IsSuccess);
        Assert.Equal(code, result.Error.Definition.Code);
        Assert.Equal("titles.update", result.Error.Operation);
    }
}
