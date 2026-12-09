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
            ClassMark = SubmittedField.Of(" 851.486 "),
            Author = SubmittedField.Of(" 羅智成 "),
            Publisher = SubmittedField.Of(" 聯經 "),
            Subject = SubmittedField.Of(" 現代詩 "),
            LanguageId = SubmittedField.Of(" chi "),
            Binding = SubmittedField.Of(" thread-bound "),
        };

        var title = Valid(request);

        Assert.Equal(
            ("光之書", "BK", "9789570812345", "851.486", "羅智成", "聯經", "現代詩", "chi", "thread-bound"),
            (title.Title, title.MaterialTypeId, title.Isbn, title.ClassMark, title.Author, title.Publisher, title.Subject, title.LanguageId, title.Binding));
    }

    [Fact]
    public void Rule_013_2_an_optional_field_that_is_missing_null_or_empty_after_trimming_is_absent()
    {
        var request = TitleRequests.Minimal with
        {
            Isbn = SubmittedField.Of("   "),
            ClassMark = SubmittedField.Of(""),
            Author = SubmittedField.Absent,
            Publisher = SubmittedField.Of(" \t "),
            Subject = SubmittedField.Of("　"),
            LanguageId = SubmittedField.Of(" "),
            Binding = SubmittedField.Of(" "),
        };

        var title = Valid(request);

        Assert.Equal(
            (null, null, null, null, null, null, null),
            (title.Isbn, title.ClassMark, title.Author, title.Publisher, title.Subject, title.LanguageId, title.Binding));
    }

    [Fact]
    public void Rule_013_2_the_title_and_the_three_texts_may_have_255_characters()
    {
        var title = Valid(TitleRequests.Minimal with
        {
            Title = SubmittedField.Of(Longest),
            Author = SubmittedField.Of(Longest),
            Publisher = SubmittedField.Of(Longest),
            Subject = SubmittedField.Of(Longest),
        });

        Assert.Equal(255, title.Title.Length);
    }

    public static TheoryData<string, AddTitleRequest, ApplicationErrorDefinition> InvalidRequests => new()
    {
        { "malformed body", AddTitleRequest.Malformed, TitleErrorDefinitions.InvalidRequest },
        { "title number", TitleRequests.Minimal with { Title = SubmittedField.WrongType }, TitleErrorDefinitions.InvalidRequest },
        { "binding number, the last field", TitleRequests.Minimal with { Binding = SubmittedField.WrongType }, TitleErrorDefinitions.InvalidRequest },
        { "wrong type before an invalid title", new AddTitleRequest { LanguageId = SubmittedField.WrongType }, TitleErrorDefinitions.InvalidRequest },
        { "title missing", TitleRequests.Minimal with { Title = SubmittedField.Absent }, TitleErrorDefinitions.InvalidTitle },
        { "title only white space", TitleRequests.Minimal with { Title = SubmittedField.Of(" 　 ") }, TitleErrorDefinitions.InvalidTitle },
        { "title of 256", TitleRequests.Minimal with { Title = SubmittedField.Of(Long) }, TitleErrorDefinitions.InvalidTitle },
        { "material type missing", TitleRequests.Minimal with { MaterialTypeId = SubmittedField.Absent }, TitleErrorDefinitions.InvalidMaterialType },
        { "material type empty", TitleRequests.Minimal with { MaterialTypeId = SubmittedField.Of("  ") }, TitleErrorDefinitions.InvalidMaterialType },
        { "author of 256", TitleRequests.Minimal with { Author = SubmittedField.Of(Long) }, TitleErrorDefinitions.InvalidAuthor },
        { "publisher of 256", TitleRequests.Minimal with { Publisher = SubmittedField.Of(Long) }, TitleErrorDefinitions.InvalidPublisher },
        { "subject of 256", TitleRequests.Minimal with { Subject = SubmittedField.Of(Long) }, TitleErrorDefinitions.InvalidSubject },
        { "binding unknown", TitleRequests.Minimal with { Binding = SubmittedField.Of("leather") }, TitleErrorDefinitions.InvalidBinding },
        { "binding in other letter case", TitleRequests.Minimal with { Binding = SubmittedField.Of("Paperback") }, TitleErrorDefinitions.InvalidBinding },
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public void Rules_013_2_and_5_refuse_each_invalid_field_with_its_code(string name, AddTitleRequest request, ApplicationErrorDefinition expected)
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
            ClassMark = SubmittedField.Of("85"),
            Author = SubmittedField.Of(Long),
            Publisher = SubmittedField.Of(Long),
            Subject = SubmittedField.Of(Long),
            Binding = SubmittedField.Of("leather"),
        };

        Assert.Same(TitleErrorDefinitions.InvalidTitle, ErrorOf(everythingWrong));
        Assert.Same(TitleErrorDefinitions.InvalidMaterialType, ErrorOf(everythingWrong with
        {
            Title = SubmittedField.Of("A")
        }));
        var withMaterialType = everythingWrong with
        {
            Title = SubmittedField.Of("A"),
            MaterialTypeId = SubmittedField.Of("BK")
        };
        Assert.Same(TitleErrorDefinitions.InvalidIsbn, ErrorOf(withMaterialType));
        Assert.Same(TitleErrorDefinitions.InvalidClassMark, ErrorOf(withMaterialType with
        {
            Isbn = SubmittedField.Absent
        }));
        var withClassMark = withMaterialType with
        {
            Isbn = SubmittedField.Absent,
            ClassMark = SubmittedField.Absent
        };
        Assert.Same(TitleErrorDefinitions.InvalidAuthor, ErrorOf(withClassMark));
        Assert.Same(TitleErrorDefinitions.InvalidPublisher, ErrorOf(withClassMark with
        {
            Author = SubmittedField.Absent
        }));
        Assert.Same(
            TitleErrorDefinitions.InvalidSubject,
            ErrorOf(withClassMark with
            {
                Author = SubmittedField.Absent,
                Publisher = SubmittedField.Absent
            }));
        Assert.Same(
            TitleErrorDefinitions.InvalidBinding,
            ErrorOf(withClassMark with
            {
                Author = SubmittedField.Absent,
                Publisher = SubmittedField.Absent,
                Subject = SubmittedField.Absent
            }));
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
            Isbn = SubmittedField.Of(isbn)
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
            Isbn = SubmittedField.Of(isbn)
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
    public void Rule_013_5_leaves_the_material_type_and_the_language_to_the_lists_of_the_library_system()
    {
        var title = Valid(TitleRequests.Minimal with
        {
            MaterialTypeId = SubmittedField.Of("NO SUCH TYPE"),
            LanguageId = SubmittedField.Of("xx"),
        });

        Assert.Equal(("NO SUCH TYPE", "xx"), (title.MaterialTypeId, title.LanguageId));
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
