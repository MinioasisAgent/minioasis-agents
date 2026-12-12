using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Requests;
using Minioasis.Application.Tests.Titles.TestDoubles;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Requests;
using Xunit;

namespace Minioasis.Application.Tests.Titles.Models;

public sealed class NewCopyTests
{
    [Fact]
    public void Rule_013_6_trims_the_barcode_and_the_shelf_mark_and_keeps_the_letter_case()
    {
        Assert.True(NewCopy.TryCreate(TitleRequests.Copy("42", "  b000123\t", " 851.486 8563:2 "), out var copy, out _));

        Assert.Equal(("b000123", "851.486 8563:2"), (copy.Barcode, copy.ShelfMark));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" 　 ")]
    public void Rule_013_6_a_shelf_mark_that_is_missing_or_empty_after_trimming_is_absent(string? shelfMark)
    {
        Assert.True(NewCopy.TryCreate(TitleRequests.Copy("42", "B1", shelfMark), out var copy, out _));

        Assert.Null(copy.ShelfMark);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData(" 　 ", null)]
    [InlineData(" 誠品書店 ", "誠品書店")]
    public void Rule_026_5_a_source_is_trimmed_and_one_that_is_missing_or_empty_after_trimming_is_none(string? source, string? expected)
    {
        Assert.True(NewCopy.TryCreate(TitleRequests.Copy("42", "B1", source: source), out var copy, out _));

        Assert.Equal(expected, copy.Source);
    }

    [Fact]
    public void Rule_013_6_accepts_a_barcode_of_32_characters_and_a_shelf_mark_of_255()
    {
        Assert.True(NewCopy.TryCreate(TitleRequests.Copy("42", new string('B', 32), new string('S', 255)), out var copy, out _));

        Assert.Equal((32, 255), (copy.Barcode.Length, copy.ShelfMark!.Length));
    }

    public static TheoryData<string, AddCopyRequest, ApplicationErrorDefinition> InvalidRequests => new()
    {
        { "malformed body", new AddCopyRequest("42") { IsMalformed = true }, TitleErrorDefinitions.InvalidRequest },
        { "barcode number", new AddCopyRequest("42") { Barcode = SubmittedField.WrongType }, TitleErrorDefinitions.InvalidRequest },
        { "shelf mark number", TitleRequests.Copy("42", "B1") with { ShelfMark = SubmittedField.WrongType }, TitleErrorDefinitions.InvalidRequest },
        { "source number", TitleRequests.Copy("42", "B1") with { Source = SubmittedField.WrongType }, TitleErrorDefinitions.InvalidRequest },
        { "barcode missing", TitleRequests.Copy("42", null), TitleErrorDefinitions.InvalidBarcode },
        { "barcode only white space", TitleRequests.Copy("42", " \t "), TitleErrorDefinitions.InvalidBarcode },
        { "barcode of 33", TitleRequests.Copy("42", new string('B', 33)), TitleErrorDefinitions.InvalidBarcode },
        { "barcode before shelf mark", TitleRequests.Copy("42", "", new string('S', 256)), TitleErrorDefinitions.InvalidBarcode },
        { "shelf mark of 256", TitleRequests.Copy("42", "B1", new string('S', 256)), TitleErrorDefinitions.InvalidShelfMark },
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public void Rule_013_6_refuses_each_invalid_field_with_its_code(string name, AddCopyRequest request, ApplicationErrorDefinition expected)
    {
        Assert.False(NewCopy.TryCreate(request, out var copy, out var error), name);
        Assert.Null(copy);
        Assert.Same(expected, error);
    }
}
