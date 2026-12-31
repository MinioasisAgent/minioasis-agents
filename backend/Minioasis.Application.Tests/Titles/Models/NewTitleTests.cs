using Minioasis.Application.Shared.Errors;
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
            Title = "　 光之書 \t",
            MaterialTypeId = " BK ",
            Isbn = " 978-957-08-1234-3 ",
            NoIsbn = false,
            ClassMark = " 851.486 ",
            NoAuthor = false,
            Author = " 羅智成 ",
            PublisherId = " 6 ",
            SeriesId = " 31 ",
            Subject = " 現代詩 ",
            LanguageIds = [" chi ", "eng"],
            TagIds = [" 41", "40 "],
            Binding = " thread-bound ",
        };

        var title = Valid(request);

        Assert.Equal(
            ("光之書", "BK", "9789570812343", "851.486", "羅智成", "6", "31", "現代詩", "thread-bound"),
            (title.Title, title.MaterialTypeId, title.Isbn, title.ClassMark, title.Author, title.PublisherId, title.SeriesId, title.Subject, title.Binding));
        Assert.Equal(["chi", "eng"], title.LanguageIds);
        Assert.Equal(["41", "40"], title.TagIds);
    }

    [Fact]
    public void Rule_013_2_an_optional_field_that_is_missing_null_or_empty_after_trimming_is_absent()
    {
        var request = TitleRequests.Minimal with
        {
            ClassMark = "",
            PublisherId = " \t ",
            SeriesId = "",
            Subject = "　",
            TagIds = null,
            Binding = " ",
        };

        var title = Valid(request);

        Assert.Equal(
            (null, null, null, null, null),
            (title.ClassMark, title.PublisherId, title.SeriesId, title.Subject, title.Binding));
        Assert.Empty(title.TagIds);
    }

    [Fact]
    public void Rule_032_1_without_an_isbn_writes_none_whatever_the_isbn_holds()
    {
        var title = Valid(TitleRequests.Minimal with
        {
            Isbn = "not an ISBN",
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
            Isbn = isbn is null ? null : isbn,
            NoIsbn = false,
        }));
    }

    [Fact]
    public void Rule_032_7_without_an_author_writes_none_whatever_the_author_holds()
    {
        var title = Valid(TitleRequests.Minimal with
        {
            NoAuthor = true,
            Author = Long,
        });

        Assert.Null(title.Author);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t ")]
    public void Rule_032_7_requires_the_author_when_the_title_is_not_marked_as_having_none(string? author)
    {
        Assert.Same(TitleErrorDefinitions.AuthorRequired, ErrorOf(TitleRequests.Minimal with
        {
            NoAuthor = false,
            Author = author is null ? null : author,
        }));
    }

    [Fact]
    public void Rule_032_2_and_3_accept_10_languages_and_20_tags()
    {
        string[] held = [.. Enumerable.Range(1, 10).Select(number => $"l{number}")];
        Assert.True(
            NewTitle.TryCreate(
                TitleRequests.Minimal with
                {
                    LanguageIds = held,
                    TagIds = [.. Enumerable.Range(1, 20).Select(number => $"{number}")],
                },
                new StoredTitle { LanguageIds = held },
                out var title,
                out var error),
            error?.Code);

        Assert.Equal((10, 20), (title.LanguageIds.Count, title.TagIds.Count));
    }

    [Fact]
    public void Rule_032_2_and_3_leave_the_lists_to_the_library_system()
    {
        var title = Valid(TitleRequests.Minimal with
        {
            PublisherId = "not a number",
            SeriesId = "0",
            TagIds = ["Poetry"],
        });

        Assert.Equal(("not a number", "0", "Poetry"), (title.PublisherId, title.SeriesId, title.TagIds[0]));
    }

    [Fact]
    public void Rule_013_2_the_title_and_the_three_texts_may_have_255_characters()
    {
        var title = Valid(TitleRequests.Minimal with
        {
            Title = Longest,
            NoAuthor = false,
            Author = Longest,
            Subject = Longest,
        });

        Assert.Equal(255, title.Title.Length);
    }

    public static TheoryData<string, AddTitleRequest, ApplicationErrorDefinition> InvalidRequests => new()
    {
        { "no-ISBN mark missing", TitleRequests.Minimal with { NoIsbn = null }, RequestErrorDefinitions.InvalidRequest },
        { "no-author mark missing", TitleRequests.Minimal with { NoAuthor = null }, RequestErrorDefinitions.InvalidRequest },
        { "no-author mark missing with an invalid title", TitleRequests.Minimal with { NoAuthor = null, Title = null }, RequestErrorDefinitions.InvalidRequest },
        { "title missing", TitleRequests.Minimal with { Title = null }, TitleErrorDefinitions.InvalidTitle },
        { "title only white space", TitleRequests.Minimal with { Title = " 　 " }, TitleErrorDefinitions.InvalidTitle },
        { "title of 256", TitleRequests.Minimal with { Title = Long }, TitleErrorDefinitions.InvalidTitle },
        { "material type missing", TitleRequests.Minimal with { MaterialTypeId = null }, TitleErrorDefinitions.InvalidMaterialType },
        { "material type empty", TitleRequests.Minimal with { MaterialTypeId = "  " }, TitleErrorDefinitions.InvalidMaterialType },
        { "author of 256", TitleRequests.Minimal with { NoAuthor = false, Author = Long }, TitleErrorDefinitions.InvalidAuthor },
        { "subject of 256", TitleRequests.Minimal with { Subject = Long }, TitleErrorDefinitions.InvalidSubject },
        { "languages missing", TitleRequests.Minimal with { LanguageIds = null }, TitleErrorDefinitions.InvalidLanguage },
        { "no language", TitleRequests.Minimal with { LanguageIds = [] }, TitleErrorDefinitions.InvalidLanguage },
        { "a language twice", TitleRequests.Minimal with { LanguageIds = ["chi", " chi "] }, TitleErrorDefinitions.InvalidLanguage },
        { "an empty language", TitleRequests.Minimal with { LanguageIds = ["chi", " "] }, TitleErrorDefinitions.InvalidLanguage },
        { "21 tags", TitleRequests.Minimal with { TagIds = [.. Enumerable.Range(1, 21).Select(number => $"{number}")] }, TitleErrorDefinitions.InvalidTag },
        { "a tag twice", TitleRequests.Minimal with { TagIds = ["40", "41", "40"] }, TitleErrorDefinitions.InvalidTag },
        { "a tag null", TitleRequests.Minimal with { TagIds = ["40", null] }, TitleErrorDefinitions.InvalidTag },
        { "an empty tag", TitleRequests.Minimal with { TagIds = [""] }, TitleErrorDefinitions.InvalidTag },
        { "binding unknown", TitleRequests.Minimal with { Binding = "leather" }, TitleErrorDefinitions.InvalidBinding },
        { "the former binding paperback", TitleRequests.Minimal with { Binding = "paperback" }, TitleErrorDefinitions.InvalidBinding },
        { "binding in other letter case", TitleRequests.Minimal with { Binding = "Softcover" }, TitleErrorDefinitions.InvalidBinding },
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public void Rules_013_2_and_5_and_032_1_to_3_and_7_refuse_each_invalid_field_with_its_code(string name, AddTitleRequest request, ApplicationErrorDefinition expected)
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
            Title = Long,
            Isbn = "123",
            NoIsbn = false,
            Issn = "1234",
            ClassMark = "85",
            NoAuthor = false,
            Author = Long,
            PublisherId = "not a number",
            SeriesId = "not a number",
            Subject = Long,
            LanguageIds = ["chi", "chi"],
            TagIds = ["40", "40"],
            Binding = "leather",
        };

        var steps = new (ApplicationErrorDefinition Expected, Func<AddTitleRequest, AddTitleRequest> Fix)[]
        {
            (TitleErrorDefinitions.InvalidTitle, request => request with { Title = "A" }),
            (TitleErrorDefinitions.InvalidMaterialType, request => request with { MaterialTypeId = "BK" }),
            (TitleErrorDefinitions.InvalidIsbn, request => request with { Isbn = null }),
            (TitleErrorDefinitions.IsbnRequired, request => request with { NoIsbn = true }),
            (TitleErrorDefinitions.InvalidIssn, request => request with { Issn = null }),
            (TitleErrorDefinitions.InvalidClassMark, request => request with { ClassMark = null }),
            (TitleErrorDefinitions.InvalidAuthor, request => request with { Author = null }),
            (TitleErrorDefinitions.AuthorRequired, request => request with { NoAuthor = true }),
            (TitleErrorDefinitions.InvalidSubject, request => request with { Subject = null }),
            (TitleErrorDefinitions.InvalidLanguage, request => request with { LanguageIds = ["chi"] }),
            (TitleErrorDefinitions.InvalidTag, request => request with { TagIds = null }),
            (TitleErrorDefinitions.InvalidBinding, request => request with { Binding = null }),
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
    [InlineData("9789570812343", "9789570812343")]
    [InlineData("978-957-08-1234-3", "9789570812343")]
    [InlineData("978 957 08 1234 3", "9789570812343")]
    [InlineData("9791199999992", "9791199999992")]
    [InlineData("9570812346", "9570812346")]
    [InlineData("957-08-1246-X", "957081246X")]
    [InlineData("957081246x", "957081246X")]
    [InlineData("7777777777", "7777777777")]
    public void Rule_013_3_removes_spaces_and_hyphens_and_makes_x_upper_case(string isbn, string stored)
    {
        var title = Valid(TitleRequests.Minimal with
        {
            Isbn = isbn,
            NoIsbn = false,
        });

        Assert.Equal(stored, title.Isbn);
    }

    /// <summary>The first four numbers have a correct check digit, so that only their form is wrong.</summary>
    [Theory]
    [InlineData("978000000020")]
    [InlineData("97895708123430")]
    [InlineData("X00000000X")]
    [InlineData("978957081234Q")]
    [InlineData("978957081234")]
    [InlineData("97895708123433")]
    [InlineData("95708124X6")]
    [InlineData("X570812346")]
    [InlineData("978957081234X")]
    [InlineData("957081246Y")]
    [InlineData("957.081246X")]
    [InlineData("957081234٦")]
    [InlineData("978\t9570812343")]
    [InlineData("--")]
    public void Rule_013_3_check_1_refuses_an_isbn_of_another_form(string isbn)
    {
        AssertIsbnRefused(isbn);
    }

    /// <summary>Each number has a correct check digit, so that only its first digits are wrong.</summary>
    [Theory]
    [InlineData("9779570812344")]
    [InlineData("9790570812349")]
    [InlineData("979-0-5708-1234-9")]
    [InlineData("4006381333931")]
    public void Rule_013_3_check_2_refuses_13_digits_that_do_not_start_as_the_isbn_of_a_book(string isbn)
    {
        AssertIsbnRefused(isbn);
    }

    /// <summary>A wrong last digit, one wrong digit elsewhere, and two neighbouring digits swapped.</summary>
    [Theory]
    [InlineData("9789570812345")]
    [InlineData("9789510812343")]
    [InlineData("9789578012343")]
    [InlineData("9570812349")]
    [InlineData("957081234X")]
    [InlineData("9570812460")]
    [InlineData("9510812346")]
    [InlineData("9750812346")]
    public void Rule_013_3_check_3_refuses_a_wrong_check_digit(string isbn)
    {
        AssertIsbnRefused(isbn);
    }

    [Theory]
    [InlineData("0000000000")]
    [InlineData("0-00-000000-0")]
    [InlineData("9780000000002")]
    public void Rule_013_3_check_4_refuses_the_placeholder(string isbn)
    {
        AssertIsbnRefused(isbn);
    }

    [Theory]
    [InlineData("0376-4583", "0376-4583")]
    [InlineData("03764583", "0376-4583")]
    [InlineData(" 0376 4583 ", "0376-4583")]
    [InlineData("0-3-7-6-4-5-8-3", "0376-4583")]
    [InlineData("0376-463x", "0376-463X")]
    [InlineData("0376463X", "0376-463X")]
    public void Rule_048_1_stores_the_issn_as_four_characters_a_hyphen_and_four(string issn, string stored)
    {
        Assert.Equal(stored, Valid(TitleRequests.Minimal with
        {
            Issn = issn
        }).Issn);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t ")]
    public void Rule_048_1_an_issn_that_is_missing_null_or_empty_after_trimming_is_none(string? issn)
    {
        Assert.Null(Valid(TitleRequests.Minimal with
        {
            Issn = issn
        }).Issn);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Rule_048_1_the_issn_does_not_depend_on_the_no_isbn_mark(bool noIsbn)
    {
        var title = Valid(TitleRequests.Minimal with
        {
            Isbn = "9789570812343",
            NoIsbn = noIsbn,
            Issn = "0376-4583",
        });

        Assert.Equal("0376-4583", title.Issn);
    }

    /// <summary>The first two numbers have a correct check digit, so that only their form is wrong.</summary>
    [Theory]
    [InlineData("037645838")]
    [InlineData("0376-458T")]
    [InlineData("0376458")]
    [InlineData("037645831")]
    [InlineData("0376-458Y")]
    [InlineData("X376-4583")]
    [InlineData("037x-4583")]
    [InlineData("0376.4583")]
    [InlineData("0376\t4583")]
    [InlineData("0376-458١")]
    [InlineData("9789570812345")]
    [InlineData("--")]
    public void Rule_048_1_refuses_an_issn_of_another_form(string issn)
    {
        AssertIssnRefused(issn);
    }

    /// <summary>A wrong last character, one wrong digit elsewhere, and two neighbouring digits swapped.</summary>
    [Theory]
    [InlineData("0376-4584")]
    [InlineData("0376-458X")]
    [InlineData("0376-4630")]
    [InlineData("0316-4583")]
    [InlineData("0736-4583")]
    public void Rule_048_1_refuses_a_wrong_check_digit(string issn)
    {
        AssertIssnRefused(issn);
    }

    [Theory]
    [InlineData("00000000")]
    [InlineData("0000-0000")]
    public void Rule_048_1_refuses_the_placeholder(string issn)
    {
        AssertIssnRefused(issn);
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
            ClassMark = classMark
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
            ClassMark = classMark
        }));
    }

    [Theory]
    [InlineData("softcover")]
    [InlineData("hardcover")]
    [InlineData("thread-bound")]
    [InlineData("spiral")]
    public void Rule_013_5_accepts_each_of_the_four_bindings(string binding)
    {
        Assert.Equal(binding, Valid(TitleRequests.Minimal with
        {
            Binding = binding
        }).Binding);
    }

    [Fact]
    public void Rule_013_5_leaves_the_material_type_to_the_list_of_the_library_system()
    {
        var title = Valid(TitleRequests.Minimal with
        {
            MaterialTypeId = "NO SUCH TYPE",
        });

        Assert.Equal("NO SUCH TYPE", title.MaterialTypeId);
    }

    [Theory]
    [InlineData("chi")]
    [InlineData("eng")]
    [InlineData(" may ")]
    public void Rule_050_2_accepts_each_of_the_three_languages(string languageId)
    {
        Assert.Equal([languageId.Trim()], Valid(TitleRequests.Minimal with
        {
            LanguageIds = [languageId]
        }).LanguageIds);
    }

    [Theory]
    [InlineData("jpn")]
    [InlineData("zho")]
    [InlineData("Chi")]
    [InlineData("Malay")]
    public void Rule_050_2_refuses_a_language_that_is_not_exactly_one_of_the_three(string languageId)
    {
        Assert.Same(TitleErrorDefinitions.InvalidLanguage, ErrorOf(TitleRequests.Minimal with
        {
            LanguageIds = ["eng", languageId]
        }));
    }

    [Fact]
    public void Rule_050_2_accepts_a_language_outside_the_three_only_when_it_is_held_exactly_after_trimming()
    {
        Assert.True(
            NewTitle.TryCreate(TitleRequests.Minimal with
            {
                LanguageIds = ["tib", "chi"]
            }, new StoredTitle { LanguageIds = [" tib "] }, out var title, out var error),
            error?.Code);
        Assert.Equal(["tib", "chi"], title.LanguageIds);
        Assert.False(NewTitle.TryCreate(TitleRequests.Minimal with
        {
            LanguageIds = ["TIB"]
        }, new StoredTitle { LanguageIds = ["tib"] }, out _, out error));
        Assert.Same(TitleErrorDefinitions.InvalidLanguage, error);
    }

    [Fact]
    public void Rule_050_2_keeps_the_limit_of_10_languages_for_an_edit_with_held_codes()
    {
        // addTitle can send at most the three languages, so only an edit that keeps held codes reaches the limit.
        string[] held = [.. Enumerable.Range(1, 9).Select(number => $"l{number}")];

        Assert.True(
            NewTitle.TryCreate(TitleRequests.Minimal with
            {
                LanguageIds = [.. held, "chi"]
            }, new StoredTitle { LanguageIds = held }, out var title, out var error),
            error?.Code);
        Assert.Equal(10, title.LanguageIds.Count);

        Assert.False(NewTitle.TryCreate(TitleRequests.Minimal with
        {
            LanguageIds = [.. held, "chi", "eng"]
        }, new StoredTitle { LanguageIds = held }, out _, out error));
        Assert.Same(TitleErrorDefinitions.InvalidLanguage, error);
    }

    private static void AssertIsbnRefused(string isbn)
    {
        Assert.Same(TitleErrorDefinitions.InvalidIsbn, ErrorOf(TitleRequests.Minimal with
        {
            Isbn = isbn,
            NoIsbn = false,
        }));
    }

    private static void AssertIssnRefused(string issn)
    {
        Assert.Same(TitleErrorDefinitions.InvalidIssn, ErrorOf(TitleRequests.Minimal with
        {
            Issn = issn
        }));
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
