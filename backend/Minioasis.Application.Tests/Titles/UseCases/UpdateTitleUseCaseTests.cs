using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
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
            TitleRecordResult = record,
            CopyMaterialTypes =
                [new(19, "MAG"), new(17, null), new(18, "BK"), new(20, "bk")],
        };

        var result = await UpdateAsync(koha, "42", TitleRequests.Complete);

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(new TitleChangedResponse("42"), result.Value);
        Assert.Equal(
            [
                "listMaterialTypes", "readTitleRecord", "readEntries 6,31,41,40", "updateTitle", "listCopyMaterialTypes",
                "setCopyMaterialType 17 BK", "setCopyMaterialType 19 BK", "setCopyMaterialType 20 BK",
            ],
            koha.Calls);
        Assert.Equal(42, koha.RequestedTitleId!.Value);
        Assert.Same(record, koha.UpdatedRecord);
        Assert.Equal(
            ("光之書", "9789570812343", "0376-4583", "paperback"),
            (koha.SentTitle!.Title, koha.SentTitle.Isbn, koha.SentTitle.Issn, koha.SentTitle.Binding));
    }

    [Fact]
    public async Task Rule_4_a_save_with_an_unchanged_material_type_still_sets_every_copy_that_differs()
    {
        var koha = new FakeTitleKoha
        {
            CopyMaterialTypes = [new(17, "BK"), new(18, "MAG")],
        };

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal);

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal("setCopyMaterialType 18 BK", Assert.Single(koha.Calls, call => call.StartsWith("setCopy", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Rule_4_a_failed_copy_stops_the_copies_that_remain()
    {
        var koha = new FakeTitleKoha { CopyMaterialTypes = [new(17, "MAG"), new(18, "MAG"), new(19, "MAG")] };
        koha.Failures["setCopyMaterialType 18 BK"] = KohaFailure.Unavailable();

        await Assert.ThrowsAsync<KohaFailedException>(() => UpdateAsync(koha, "42", TitleRequests.Minimal));

        Assert.Equal(
            ["setCopyMaterialType 17 BK", "setCopyMaterialType 18 BK"],
            koha.Calls.Where(call => call.StartsWith("setCopy", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Rule_8_a_failed_save_is_sent_once_and_no_copy_is_changed()
    {
        var koha = new FakeTitleKoha { CopyMaterialTypes = [new(17, "MAG")] };
        koha.Failures["updateTitle"] = KohaFailure.Unavailable();

        await Assert.ThrowsAsync<KohaFailedException>(() => UpdateAsync(koha, "42", TitleRequests.Minimal));

        Assert.Equal("updateTitle", koha.Calls[^1]);
        Assert.Single(koha.Calls, call => call == "updateTitle");
    }

    [Theory]
    [InlineData("0")]
    [InlineData("042")]
    [InlineData("x")]
    [InlineData("2147483648")]
    public async Task Rule_1_an_invalid_number_is_refused_without_calling_koha(string id)
    {
        var koha = new FakeTitleKoha();

        var result = await UpdateAsync(koha, id, new AddTitleRequest());

        AssertError(result, "titles.invalid_identifier");
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rule_2_an_invalid_body_is_refused_without_calling_koha()
    {
        var koha = new FakeTitleKoha();

        var result = await UpdateAsync(koha, "42", TitleRequests.Complete with
        {
            Title = " "
        });

        AssertError(result, "titles.invalid_title");
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rule_2_a_material_type_not_in_the_list_is_accepted_only_when_the_record_holds_it()
    {
        var kept = new FakeTitleKoha { TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "OLD" }) };
        var other = new FakeTitleKoha { TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "OLD" }) };

        var accepted = await UpdateAsync(kept, "42", TitleRequests.Minimal with
        {
            MaterialTypeId = "OLD"
        });
        var refused = await UpdateAsync(other, "42", TitleRequests.Minimal with
        {
            MaterialTypeId = "NEW"
        });

        Assert.True(accepted.IsSuccess, accepted.Error?.Definition.Code);
        Assert.Equal("OLD", kept.SentTitle!.MaterialTypeId);
        AssertError(refused, "titles.invalid_material_type");
        Assert.DoesNotContain("updateTitle", other.Calls);
    }

    [Fact]
    public async Task Rule_050_2_a_language_outside_the_three_is_accepted_only_when_the_record_holds_it()
    {
        var held = new StoredTitle { MaterialTypeId = "BK", LanguageIds = ["chi", "tib", "san"] };
        var kept = new FakeTitleKoha { TitleRecordResult = Record(held) };
        var other = new FakeTitleKoha { TitleRecordResult = Record(held) };

        var accepted = await UpdateAsync(kept, "42", TitleRequests.Minimal with
        {
            LanguageIds = ["san", "eng", "tib"]
        });
        var refused = await UpdateAsync(other, "42", TitleRequests.Minimal with
        {
            LanguageIds = ["tib", "TIB"]
        });
        var notHeld = await UpdateAsync(new FakeTitleKoha { TitleRecordResult = Record(held) }, "42", TitleRequests.Minimal with
        {
            LanguageIds = ["jpn"]
        });

        Assert.True(accepted.IsSuccess, accepted.Error?.Definition.Code);
        Assert.Equal(["san", "eng", "tib"], kept.SentTitle!.LanguageIds);
        AssertError(refused, "titles.invalid_language");
        AssertError(notHeld, "titles.invalid_language");
        Assert.DoesNotContain("updateTitle", other.Calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Rule_032_2_an_edit_without_a_language_is_refused_without_a_write_also_when_the_record_holds_none(bool recordHoldsOne)
    {
        var held = new StoredTitle { MaterialTypeId = "BK", LanguageIds = recordHoldsOne ? ["chi"] : [] };
        var missing = new FakeTitleKoha { TitleRecordResult = Record(held) };
        var empty = new FakeTitleKoha { TitleRecordResult = Record(held) };

        AssertError(await UpdateAsync(missing, "42", TitleRequests.Minimal with
        {
            LanguageIds = null
        }), "titles.invalid_language");
        AssertError(await UpdateAsync(empty, "42", TitleRequests.Minimal with
        {
            LanguageIds = []
        }), "titles.invalid_language");

        Assert.DoesNotContain("updateTitle", missing.Calls);
        Assert.DoesNotContain("updateTitle", empty.Calls);
    }

    [Fact]
    public async Task Rule_032_7_an_edit_marked_as_having_no_author_is_sent_without_one()
    {
        var koha = new FakeTitleKoha { TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "BK", Author = "羅智成" }) };

        var result = await UpdateAsync(koha, "42", TitleRequests.Complete with
        {
            NoAuthor = true
        });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Null(koha.SentTitle!.Author);
    }

    public static TheoryData<string, AddTitleRequest, string> RefusedAuthors => new()
    {
        { "no mark", TitleRequests.Complete with { NoAuthor = null }, "invalid_request" },
        { "no author", TitleRequests.Complete with { Author = " " }, "titles.author_required" },
        { "author of 256", TitleRequests.Complete with { Author = new string('字', 256) }, "titles.invalid_author" },
    };

    [Theory]
    [MemberData(nameof(RefusedAuthors))]
    public async Task Rule_032_7_an_edit_without_the_mark_or_a_usable_author_is_refused_without_calling_koha(
        string name,
        AddTitleRequest request,
        string code)
    {
        var koha = new FakeTitleKoha();

        var result = await UpdateAsync(koha, "42", request);

        Assert.True(result.Error?.Definition.Code == code, name);
        Assert.Empty(koha.Calls);
    }

    [Fact]
    public async Task Rule_050_2_a_held_language_does_not_hide_a_later_field_that_is_not_valid()
    {
        var koha = new FakeTitleKoha { TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "BK", LanguageIds = ["tib"] }) };

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal with
        {
            LanguageIds = ["tib"],
            TagIds = ["41", "41"],
        });

        AssertError(result, "titles.invalid_tag");
        Assert.DoesNotContain("updateTitle", koha.Calls);
    }

    [Fact]
    public async Task Rule_2_a_binding_not_in_the_list_is_accepted_only_when_the_record_holds_it()
    {
        var kept = new FakeTitleKoha { TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "BK", Binding = "softcover" }) };
        var other = new FakeTitleKoha { TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "BK", Binding = "softcover" }) };

        var accepted = await UpdateAsync(kept, "42", TitleRequests.Minimal with
        {
            Binding = " softcover "
        });
        var refused = await UpdateAsync(other, "42", TitleRequests.Minimal with
        {
            Binding = "leather"
        });

        Assert.True(accepted.IsSuccess, accepted.Error?.Definition.Code);
        Assert.Equal("softcover", kept.SentTitle!.Binding);
        AssertError(refused, "titles.invalid_binding");
        Assert.DoesNotContain("updateTitle", other.Calls);
    }

    [Theory]
    [InlineData("9789570812345", "9789570812345")]
    [InlineData(" 978-957-08-1234-5 ", "978-957-08-1234-5")]
    [InlineData("957-08-1234-x", " 957-08-1234-x")]
    [InlineData("0000000000", "0000000000")]
    [InlineData("9789570812343 (pbk.)", "9789570812343 (pbk.)")]
    public async Task Rule_2_an_isbn_that_is_not_valid_is_kept_as_held_and_only_trimmed(string held, string sent)
    {
        var koha = new FakeTitleKoha { TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "BK", Isbn = held }) };

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal with
        {
            Isbn = sent,
            NoIsbn = false,
        });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(held.Trim(), koha.SentTitle!.Isbn);
    }

    [Theory]
    [InlineData("03764584", "03764584")]
    [InlineData(" 0376-458x ", "0376-458x")]
    [InlineData("0000-0000", " 0000-0000")]
    [InlineData("0376-4583 (print)", "0376-4583 (print)")]
    public async Task Rule_2_an_issn_that_is_not_valid_is_kept_as_held_and_only_trimmed(string held, string sent)
    {
        var koha = new FakeTitleKoha { TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "BK", Issn = held }) };

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal with
        {
            Issn = sent
        });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(held.Trim(), koha.SentTitle!.Issn);
    }

    public static TheoryData<string, AddTitleRequest, string> NumbersThatAreNotHeld => new()
    {
        { "another ISBN", TitleRequests.Minimal with { Isbn = "9789570812346", NoIsbn = false }, "titles.invalid_isbn" },
        { "the held ISBN with hyphens", TitleRequests.Minimal with { Isbn = "978-957-08-1234-5", NoIsbn = false }, "titles.invalid_isbn" },
        { "the held ISSN as the ISBN", TitleRequests.Minimal with { Isbn = "0376-4584", NoIsbn = false }, "titles.invalid_isbn" },
        { "another ISSN", TitleRequests.Minimal with { Issn = "0376-4585" }, "titles.invalid_issn" },
        { "the held ISSN without its hyphen", TitleRequests.Minimal with { Issn = "03764584" }, "titles.invalid_issn" },
        { "the held ISBN as the ISSN", TitleRequests.Minimal with { Issn = "9789570812345" }, "titles.invalid_issn" },
        { "the held ISBN with another ISSN", TitleRequests.Minimal with { Isbn = "9789570812345", NoIsbn = false, Issn = "0376-4585" }, "titles.invalid_issn" },
        { "the held ISBN with an invalid class mark", TitleRequests.Minimal with { Isbn = "9789570812345", NoIsbn = false, ClassMark = "85" }, "titles.invalid_class_mark" },
    };

    [Theory]
    [MemberData(nameof(NumbersThatAreNotHeld))]
    public async Task Rule_2_an_isbn_or_an_issn_that_is_not_valid_is_refused_when_the_record_does_not_hold_it_in_its_place(
        string name,
        AddTitleRequest request,
        string code)
    {
        var koha = new FakeTitleKoha
        {
            TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "BK", Isbn = "9789570812345", Issn = "0376-4584" }),
        };

        var result = await UpdateAsync(koha, "42", request);

        Assert.True(result.Error?.Definition.Code == code, name);
        Assert.DoesNotContain("updateTitle", koha.Calls);
    }

    [Fact]
    public async Task Rule_2_a_valid_isbn_and_issn_are_written_in_their_stored_form_whatever_form_the_record_holds()
    {
        var koha = new FakeTitleKoha
        {
            TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "BK", Isbn = "978-957-08-1234-3", Issn = "03764583" }),
        };

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal with
        {
            Isbn = "978-957-08-1234-3",
            NoIsbn = false,
            Issn = "03764583",
        });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(("9789570812343", "0376-4583"), (koha.SentTitle!.Isbn, koha.SentTitle.Issn));
    }

    [Fact]
    public async Task Rule_2_a_held_material_type_with_outer_white_space_is_kept_and_written_trimmed()
    {
        var koha = new FakeTitleKoha { TitleRecordResult = Record(new StoredTitle { MaterialTypeId = " OLD " }) };

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal with
        {
            MaterialTypeId = "OLD"
        });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal("OLD", koha.SentTitle!.MaterialTypeId);
    }

    [Fact]
    public async Task Rule_2_a_held_language_with_outer_white_space_is_kept_and_written_trimmed()
    {
        var koha = new FakeTitleKoha { TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "BK", LanguageIds = ["tib "] }) };

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal with
        {
            LanguageIds = ["tib"]
        });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal(["tib"], koha.SentTitle!.LanguageIds);
    }

    [Fact]
    public async Task Rule_2_a_held_binding_with_outer_white_space_is_kept_and_written_trimmed()
    {
        var koha = new FakeTitleKoha { TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "BK", Binding = "leather " }) };

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal with
        {
            Binding = "leather"
        });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Equal("leather", koha.SentTitle!.Binding);
    }

    [Fact]
    public async Task Rule_8_a_title_that_koha_does_not_have_is_not_found_with_its_number_and_nothing_is_written()
    {
        var koha = new FakeTitleKoha { TitleRecordResult = null };

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal);

        AssertError(result, "titles.not_found");
        Assert.Equal(new Dictionary<string, string> { ["id"] = "42" }, result.Error!.Metadata);
        Assert.DoesNotContain("updateTitle", koha.Calls);
    }

    [Fact]
    public async Task Rule_032_3_values_that_the_record_holds_now_are_kept_without_reading_the_entries()
    {
        var koha = new FakeTitleKoha
        {
            TitleRecordResult = Record(new StoredTitle
            {
                MaterialTypeId = "BK",
                Publisher = " Old Press",
                Series = "Old Series",
                Tags = ["Poetry", "77"],
            }),
        };

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal with
        {
            PublisherId = " Old Press ",
            SeriesId = "Old Series",
            TagIds = ["77", "Poetry"],
        });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.DoesNotContain(koha.Calls, call => call.StartsWith("readEntries", StringComparison.Ordinal));
        Assert.Equal(("Old Press", "Old Series"), (koha.SentTitle!.PublisherId, koha.SentTitle.SeriesId));
        Assert.Equal(["77", "Poetry"], koha.SentTitle.TagIds);
    }

    [Fact]
    public async Task Rule_032_3_only_the_values_that_the_record_does_not_hold_are_read_and_must_be_entries()
    {
        var koha = new FakeTitleKoha
        {
            TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "BK", Publisher = "6", Tags = ["Poetry"] }),
        };

        var result = await UpdateAsync(koha, "42", TitleRequests.Minimal with
        {
            PublisherId = "6",
            SeriesId = "32",
            TagIds = ["Poetry", "40"],
        });

        Assert.True(result.IsSuccess, result.Error?.Definition.Code);
        Assert.Contains("readEntries 32,40", koha.Calls);
    }

    public static TheoryData<string, AddTitleRequest, string> RefusedEntries => new()
    {
        { "publisher neither an entry nor held", TitleRequests.Minimal with { PublisherId = "New Press" }, "titles.invalid_publisher" },
        { "held publisher in another letter case", TitleRequests.Minimal with { PublisherId = "old press" }, "titles.invalid_publisher" },
        { "series of another list", TitleRequests.Minimal with { SeriesId = "5" }, "titles.invalid_series" },
        { "tag neither an entry nor held", TitleRequests.Minimal with { TagIds = ["Poetry", "Novels"] }, "titles.invalid_tag" },
        { "the publisher of the series place", TitleRequests.Minimal with { SeriesId = "Old Press" }, "titles.invalid_series" },
    };

    [Theory]
    [MemberData(nameof(RefusedEntries))]
    public async Task Rule_032_3_a_value_that_is_neither_an_entry_of_its_list_nor_held_in_its_place_is_refused_without_a_write(
        string name,
        AddTitleRequest request,
        string code)
    {
        var koha = new FakeTitleKoha
        {
            TitleRecordResult = Record(new StoredTitle { MaterialTypeId = "BK", Publisher = "Old Press", Tags = ["Poetry"] }),
        };

        var result = await UpdateAsync(koha, "42", request);

        Assert.True(result.Error?.Definition.Code == code, name);
        Assert.DoesNotContain("updateTitle", koha.Calls);
    }

    [Fact]
    public async Task Rule_032_3_a_failed_read_of_the_entries_is_reported_without_a_write()
    {
        var koha = new FakeTitleKoha { CatalogueListFailure = KohaFailure.Unavailable() };

        await Assert.ThrowsAsync<KohaFailedException>(() => UpdateAsync(koha, "42", TitleRequests.Complete));

        Assert.DoesNotContain("updateTitle", koha.Calls);
    }

    private static TitleRecord Record(StoredTitle fields) =>
        new TitleRecord(fields, "the record");

    private static Task<ApplicationResult<TitleChangedResponse>> UpdateAsync(FakeTitleKoha koha, string id, AddTitleRequest fields) =>
        new UpdateTitleUseCase(koha, koha, koha).ExecuteAsync(new UpdateTitleRequest(id, fields), TestContext.Current.CancellationToken);

    private static void AssertError(ApplicationResult<TitleChangedResponse> result, string code)
    {
        Assert.False(result.IsSuccess);
        Assert.Equal(code, result.Error.Definition.Code);
    }
}
