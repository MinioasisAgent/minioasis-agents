using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Requests;
using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Requests;
using Xunit;

namespace Minioasis.Application.Tests.Titles.Models;

public sealed class NewTitleTests
{
    private static readonly string Long = new('字', 256);
    private static readonly string Longest = new('字', 255);

    [Fact]
    public void Rule_013_2_trims_every_text_field_and_keeps_the_values()
    {
        var request = new AddTitleRequest
        {
            Title = SubmittedField.Of("　 光之書 \t"),
            MaterialTypeId = SubmittedField.Of(" BK "),
            Isbn = SubmittedField.Of(" 978-957-08-1234-5 "),
            NoIsbn = false,
            ClassMark = SubmittedField.Of(" 851.486 "),
            Author = SubmittedField.Of(" 羅智成 "),
            PublisherId = SubmittedField.Of(" 6 "),
            SeriesId = SubmittedField.Of(" 31 "),
            Subject = SubmittedField.Of(" 現代詩 "),
            LanguageIds = SubmittedTextList.Of([" chi ", "eng"]),
            TagIds = SubmittedTextList.Of([" 41", "40 "]),
            Binding = SubmittedField.Of(" thread-bound "),
        };

        var title = Valid(request);

        Assert.Equal(
            ("光之書", "BK", "9789570812345", "851.486", "羅智成", "6", "31", "現代詩", "thread-bound"),
            (title.Title, title.MaterialTypeId, title.Isbn, title.ClassMark, title.Author, title.PublisherId, title.SeriesId, title.Subject, title.Binding));
        Assert.Equal(["chi", "eng"], title.LanguageIds);
        Assert.Equal(["41", "40"], title.TagIds);
    }

    [Fact]
    public void Rule_013_2_an_optional_field_that_is_missing_null_or_empty_after_trimming_is_absent()
    {
        var request = TitleRequests.Minimal with
        {
            ClassMark = SubmittedField.Of(""),
            Author = SubmittedField.Absent,
            PublisherId = SubmittedField.Of(" \t "),
            SeriesId = SubmittedField.Of(""),
            Subject = SubmittedField.Of("　"),
            LanguageIds = SubmittedTextList.Absent,
            TagIds = SubmittedTextList.Absent,
            Binding = SubmittedField.Of(" "),
        };

        var title = Valid(request);

        Assert.Equal(
            (null, null, null, null, null, null),
            (title.ClassMark, title.Author, title.PublisherId, title.SeriesId, title.Subject, title.Binding));
        Assert.Empty(title.LanguageIds);
        Assert.Empty(title.TagIds);
    }

    [Fact]
    public void Rule_032_1_without_an_isbn_writes_none_whatever_the_isbn_holds()
    {
        var title = Valid(TitleRequests.Minimal with
        {
            Isbn = SubmittedField.Of("not an ISBN"),
            NoIsbn = true,
        });

        Assert.Null(title.Isbn);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t ")]
    public void Rule_032_1_requires_the_isbn_when_the_title_is_not_marked_as_having_none(string? isbn)
    {
        Assert.Same(TitleErrorDefinitions.IsbnRequired, ErrorOf(TitleRequests.Minimal with
        {
            Isbn = isbn is null ? SubmittedField.Absent : SubmittedField.Of(isbn),
            NoIsbn = false,
        }));
    }

    [Fact]
    public void Rule_032_2_and_3_accept_10_languages_and_20_tags()
    {
        var title = Valid(TitleRequests.Minimal with
        {
            LanguageIds = SubmittedTextList.Of([.. Enumerable.Range(1, 10).Select(number => $"l{number}")]),
            TagIds = SubmittedTextList.Of([.. Enumerable.Range(1, 20).Select(number => $"{number}")]),
        });

        Assert.Equal((10, 20), (title.LanguageIds.Count, title.TagIds.Count));
    }

    [Fact]
    public void Rule_032_2_and_3_leave_the_lists_to_the_library_system()
    {
        var title = Valid(TitleRequests.Minimal with
        {
            PublisherId = SubmittedField.Of("not a number"),
            SeriesId = SubmittedField.Of("0"),
            TagIds = SubmittedTextList.Of(["Poetry"]),
        });

        Assert.Equal(("not a number", "0", "Poetry"), (title.PublisherId, title.SeriesId, title.TagIds[0]));
    }

    [Fact]
    public void Rule_013_2_the_title_and_the_three_texts_may_have_255_characters()
    {
        var title = Valid(TitleRequests.Minimal with
        {
            Title = SubmittedField.Of(Longest),
            Author = SubmittedField.Of(Longest),
            Subject = SubmittedField.Of(Longest),
        });

        Assert.Equal(255, title.Title.Length);
    }

    public static TheoryData<string, AddTitleRequest, ApplicationErrorDefinition> InvalidRequests => new()
    {
        { "malformed body", AddTitleRequest.Malformed, TitleErrorDefinitions.InvalidRequest },
        { "title number", TitleRequests.Minimal with { Title = SubmittedField.WrongType }, TitleErrorDefinitions.InvalidRequest },
        { "binding number, the last field", TitleRequests.Minimal with { Binding = SubmittedField.WrongType }, TitleErrorDefinitions.InvalidRequest },
        { "wrong type before an invalid title", new AddTitleRequest { SeriesId = SubmittedField.WrongType, NoIsbn = true }, TitleErrorDefinitions.InvalidRequest },
        { "no-ISBN mark missing", TitleRequests.Minimal with { NoIsbn = null }, TitleErrorDefinitions.InvalidRequest },
        { "ISBN number though no ISBN", TitleRequests.Minimal with { Isbn = SubmittedField.WrongType }, TitleErrorDefinitions.InvalidRequest },
        { "publisher number", TitleRequests.Minimal with { PublisherId = SubmittedField.WrongType }, TitleErrorDefinitions.InvalidRequest },
        { "languages not texts", TitleRequests.Minimal with { LanguageIds = SubmittedTextList.WrongType }, TitleErrorDefinitions.InvalidRequest },
        { "tags not texts", TitleRequests.Minimal with { TagIds = SubmittedTextList.WrongType }, TitleErrorDefinitions.InvalidRequest },
        { "title missing", TitleRequests.Minimal with { Title = SubmittedField.Absent }, TitleErrorDefinitions.InvalidTitle },
        { "title only white space", TitleRequests.Minimal with { Title = SubmittedField.Of(" 　 ") }, TitleErrorDefinitions.InvalidTitle },
        { "title of 256", TitleRequests.Minimal with { Title = SubmittedField.Of(Long) }, TitleErrorDefinitions.InvalidTitle },
        { "material type missing", TitleRequests.Minimal with { MaterialTypeId = SubmittedField.Absent }, TitleErrorDefinitions.InvalidMaterialType },
        { "material type empty", TitleRequests.Minimal with { MaterialTypeId = SubmittedField.Of("  ") }, TitleErrorDefinitions.InvalidMaterialType },
        { "author of 256", TitleRequests.Minimal with { Author = SubmittedField.Of(Long) }, TitleErrorDefinitions.InvalidAuthor },
        { "subject of 256", TitleRequests.Minimal with { Subject = SubmittedField.Of(Long) }, TitleErrorDefinitions.InvalidSubject },
        { "11 languages", TitleRequests.Minimal with { LanguageIds = SubmittedTextList.Of([.. Enumerable.Range(1, 11).Select(number => $"l{number}")]) }, TitleErrorDefinitions.InvalidLanguage },
        { "a language twice", TitleRequests.Minimal with { LanguageIds = SubmittedTextList.Of(["chi", " chi "]) }, TitleErrorDefinitions.InvalidLanguage },
        { "an empty language", TitleRequests.Minimal with { LanguageIds = SubmittedTextList.Of(["chi", " "]) }, TitleErrorDefinitions.InvalidLanguage },
        { "21 tags", TitleRequests.Minimal with { TagIds = SubmittedTextList.Of([.. Enumerable.Range(1, 21).Select(number => $"{number}")]) }, TitleErrorDefinitions.InvalidTag },
        { "a tag twice", TitleRequests.Minimal with { TagIds = SubmittedTextList.Of(["40", "41", "40"]) }, TitleErrorDefinitions.InvalidTag },
        { "an empty tag", TitleRequests.Minimal with { TagIds = SubmittedTextList.Of([""]) }, TitleErrorDefinitions.InvalidTag },
        { "binding unknown", TitleRequests.Minimal with { Binding = SubmittedField.Of("leather") }, TitleErrorDefinitions.InvalidBinding },
        { "binding in other letter case", TitleRequests.Minimal with { Binding = SubmittedField.Of("Paperback") }, TitleErrorDefinitions.InvalidBinding },
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public void Rules_013_2_and_5_and_032_1_to_3_refuse_each_invalid_field_with_its_code(string name, AddTitleRequest request, ApplicationErrorDefinition expected)
    {
        Assert.False(NewTitle.TryCreate(request, out var title, out var error), name);
        Assert.Null(title);
        Assert.Same(expected, error);
    }

    [Fact]
    public void Checks_the_fields_in_the_order_of_the_contract_and_names_the_first_that_is_not_valid()
    {
        var everythingWrong = new AddTitleRequest
        {
            Title = SubmittedField.Of(Long),
            Isbn = SubmittedField.Of("123"),
            NoIsbn = false,
            ClassMark = SubmittedField.Of("85"),
            Author = SubmittedField.Of(Long),
            PublisherId = SubmittedField.Of("not a number"),
            SeriesId = SubmittedField.Of("not a number"),
            Subject = SubmittedField.Of(Long),
            LanguageIds = SubmittedTextList.Of(["chi", "chi"]),
            TagIds = SubmittedTextList.Of(["40", "40"]),
            Binding = SubmittedField.Of("leather"),
        };

        var steps = new (ApplicationErrorDefinition Expected, Func<AddTitleRequest, AddTitleRequest> Fix)[]
        {
            (TitleErrorDefinitions.InvalidTitle, request => request with { Title = SubmittedField.Of("A") }),
            (TitleErrorDefinitions.InvalidMaterialType, request => request with { MaterialTypeId = SubmittedField.Of("BK") }),
            (TitleErrorDefinitions.InvalidIsbn, request => request with { Isbn = SubmittedField.Absent }),
            (TitleErrorDefinitions.IsbnRequired, request => request with { NoIsbn = true }),
            (TitleErrorDefinitions.InvalidClassMark, request => request with { ClassMark = SubmittedField.Absent }),
            (TitleErrorDefinitions.InvalidAuthor, request => request with { Author = SubmittedField.Absent }),
            (TitleErrorDefinitions.InvalidSubject, request => request with { Subject = SubmittedField.Absent }),
            (TitleErrorDefinitions.InvalidLanguage, request => request with { LanguageIds = SubmittedTextList.Absent }),
            (TitleErrorDefinitions.InvalidTag, request => request with { TagIds = SubmittedTextList.Absent }),
            (TitleErrorDefinitions.InvalidBinding, request => request with { Binding = SubmittedField.Absent }),
        };
        var request = everythingWrong;
        foreach (var (expected, fix) in steps)
        {
            Assert.Same(expected, ErrorOf(request));
            request = fix(request);
        }

        Assert.Null(ErrorOf(request));
    }

    [Theory]
    [InlineData("9789570812345", "9789570812345")]
    [InlineData("978-957-08-1234-5", "9789570812345")]
    [InlineData("978 957 08 1234 5", "9789570812345")]
    [InlineData("957-08-1234-X", "957081234X")]
    [InlineData("957081234x", "957081234X")]
    [InlineData("9570812349", "9570812349")]
    [InlineData("9789570812346", "9789570812346")]
    public void Rule_013_3_removes_spaces_and_hyphens_makes_x_upper_case_and_does_not_test_the_check_digit(string isbn, string stored)
    {
        var title = Valid(TitleRequests.Minimal with
        {
            Isbn = SubmittedField.Of(isbn),
            NoIsbn = false,
        });

        Assert.Equal(stored, title.Isbn);
    }

    [Theory]
    [InlineData("978957081234")]
    [InlineData("97895708123456")]
    [InlineData("95708123X4")]
    [InlineData("X570812345")]
    [InlineData("978957081234X")]
    [InlineData("957081234Y")]
    [InlineData("957.081234X")]
    [InlineData("957081234١")]
    [InlineData("978\t9570812345")]
    [InlineData("--")]
    public void Rule_013_3_refuses_any_other_isbn(string isbn)
    {
        Assert.Same(TitleErrorDefinitions.InvalidIsbn, ErrorOf(TitleRequests.Minimal with
        {
            Isbn = SubmittedField.Of(isbn),
            NoIsbn = false,
        }));
    }

    [Theory]
    [InlineData("857")]
    [InlineData("000")]
    [InlineData("851.486")]
    [InlineData("851.4")]
    [InlineData("851.12345678")]
    public void Rule_013_4_accepts_three_digits_with_an_optional_point_and_1_to_8_digits(string classMark)
    {
        Assert.Equal(classMark, Valid(TitleRequests.Minimal with
        {
            ClassMark = SubmittedField.Of(classMark)
        }).ClassMark);
    }

    [Theory]
    [InlineData("85")]
    [InlineData("8571")]
    [InlineData("851.")]
    [InlineData("851.123456789")]
    [InlineData("851,486")]
    [InlineData("A51.486")]
    [InlineData("851.48a")]
    [InlineData("85١")]
    [InlineData(".851")]
    [InlineData("851..4")]
    public void Rule_013_4_refuses_any_other_class_mark(string classMark)
    {
        Assert.Same(TitleErrorDefinitions.InvalidClassMark, ErrorOf(TitleRequests.Minimal with
        {
            ClassMark = SubmittedField.Of(classMark)
        }));
    }

    [Theory]
    [InlineData("paperback")]
    [InlineData("hardcover")]
    [InlineData("thread-bound")]
    [InlineData("spiral")]
    public void Rule_013_5_accepts_each_of_the_four_bindings(string binding)
    {
        Assert.Equal(binding, Valid(TitleRequests.Minimal with
        {
            Binding = SubmittedField.Of(binding)
        }).Binding);
    }

    [Fact]
    public void Rule_013_5_leaves_the_material_type_and_the_languages_to_the_lists_of_the_library_system()
    {
        var title = Valid(TitleRequests.Minimal with
        {
            MaterialTypeId = SubmittedField.Of("NO SUCH TYPE"),
            LanguageIds = SubmittedTextList.Of(["xx"]),
        });

        Assert.Equal(("NO SUCH TYPE", "xx"), (title.MaterialTypeId, title.LanguageIds[0]));
    }

    private static NewTitle Valid(AddTitleRequest request)
    {
        Assert.True(NewTitle.TryCreate(request, out var title, out var error), error?.Code);
        return title;
    }

    private static ApplicationErrorDefinition? ErrorOf(AddTitleRequest request)
    {
        NewTitle.TryCreate(request, out _, out var error);
        return error;
    }
}
