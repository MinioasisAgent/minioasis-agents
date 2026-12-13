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
        { "price text", TitleRequests.Copy("42", "B1") with { Price = SubmittedNumber.WrongType }, TitleErrorDefinitions.InvalidRequest },
        { "price text before barcode", TitleRequests.Copy("42", "") with { Price = SubmittedNumber.WrongType }, TitleErrorDefinitions.InvalidRequest },
        { "shelf mark before price", TitleRequests.Copy("42", "B1", new string('S', 256)) with { Price = SubmittedNumber.Of(0m) }, TitleErrorDefinitions.InvalidShelfMark },
        { "price 0", TitleRequests.Copy("42", "B1") with { Price = SubmittedNumber.Of(0m) }, TitleErrorDefinitions.InvalidPrice },
        { "price negative", TitleRequests.Copy("42", "B1") with { Price = SubmittedNumber.Of(-1m) }, TitleErrorDefinitions.InvalidPrice },
        { "price 0.001", TitleRequests.Copy("42", "B1") with { Price = SubmittedNumber.Of(0.001m) }, TitleErrorDefinitions.InvalidPrice },
        { "price with three decimals", TitleRequests.Copy("42", "B1") with { Price = SubmittedNumber.Of(45.905m) }, TitleErrorDefinitions.InvalidPrice },
        { "price 1000000", TitleRequests.Copy("42", "B1") with { Price = SubmittedNumber.Of(1000000m) }, TitleErrorDefinitions.InvalidPrice },
        { "price 999999.991", TitleRequests.Copy("42", "B1") with { Price = SubmittedNumber.Of(999999.991m) }, TitleErrorDefinitions.InvalidPrice },
        { "price beyond a decimal", TitleRequests.Copy("42", "B1") with { Price = SubmittedNumber.OutOfRange }, TitleErrorDefinitions.InvalidPrice },
    };

    [Theory]
    [InlineData("0.01")]
    [InlineData("45.9")]
    [InlineData("45.90")]
    [InlineData("45.900")]
    [InlineData("12")]
    [InlineData("999999.99")]
    public void Rule_031_1_accepts_a_price_from_0_01_to_999999_99_with_at_most_two_decimals(string price)
    {
        var value = decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture);

        Assert.True(NewCopy.TryCreate(TitleRequests.Copy("42", "B1") with
        {
            Price = SubmittedNumber.Of(value)
        }, out var copy, out _));

        Assert.Equal(value, copy.Price);
    }

    [Fact]
    public void Rule_031_1_a_missing_or_null_price_is_none_and_a_source_keeps_the_price()
    {
        Assert.True(NewCopy.TryCreate(TitleRequests.Copy("42", "B1"), out var none, out _));
        Assert.True(NewCopy.TryCreate(TitleRequests.Copy("42", "B1") with
        {
            Price = SubmittedNumber.Of(45.9m)
        }, out var priced, out _));

        Assert.Null(none.Price);
        Assert.Equal(45.9m, priced.WithSource("Book Fair").Price);
    }

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public void Rule_013_6_refuses_each_invalid_field_with_its_code(string name, AddCopyRequest request, ApplicationErrorDefinition expected)
    {
        Assert.False(NewCopy.TryCreate(request, out var copy, out var error), name);
        Assert.Null(copy);
        Assert.Same(expected, error);
    }
}
