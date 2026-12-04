using Minioasis.Application.Members.Policies;
using Xunit;

namespace Minioasis.Application.Tests.Members.Policies;

/// <summary>
/// The derivation of the code of a new member type (brief 004, part 3, "Add", step 2; behavior 9). The existing codes
/// are those of every category in Koha, of any type.
/// </summary>
public sealed class MemberTypeCodePolicyTests
{
    [Theory]
    [InlineData("3-book member", "3BOOKMEMBE")]
    [InlineData("Gold", "GOLD")]
    [InlineData("gold", "GOLD")]
    [InlineData("会员", "TYPE")]
    [InlineData("- - -", "TYPE")]
    [InlineData("Ünïcødé 2", "NCD2")]
    [InlineData("a1b2c3d4e5f6", "A1B2C3D4E5")]
    [InlineData("Adult (12 months)", "ADULT12MON")]
    public void Takes_the_first_10_ascii_letters_and_digits_in_upper_case_or_type(string name, string expected)
    {
        Assert.Equal(expected, MemberTypeCodePolicy.Derive(name, []));
    }

    public static TheoryData<string, string[], string> TakenCodes => new()
    {
        { "Gold", ["GOLD"], "GOLD2" },
        { "Gold", ["gold", "GOLD2"], "GOLD3" },
        { "Gold", ["Gold", "gOLD2", "GoLd3"], "GOLD4" },
        { "3-book member", ["3BOOKMEMBE"], "3BOOKMEMB2" },
        { "3-book member", ["3bookmembe"], "3BOOKMEMB2" },
        { "Gold", ["GOLD", "GOLD2", "GOLD3", "GOLD4", "GOLD5", "GOLD6", "GOLD7", "GOLD8", "GOLD9"], "GOLD10" },
        {
            "3-book member",
            ["3BOOKMEMBE", "3BOOKMEMB2", "3BOOKMEMB3", "3BOOKMEMB4", "3BOOKMEMB5", "3BOOKMEMB6", "3BOOKMEMB7", "3BOOKMEMB8", "3BOOKMEMB9"],
            "3BOOKMEM10"
        },
        { "会员", ["TYPE"], "TYPE2" },
        { "Gold", ["GOLD2", "SILVER"], "GOLD" },
        { "Gold", ["GOLDEN", "OLD"], "GOLD" },
    };

    [Theory]
    [MemberData(nameof(TakenCodes))]
    public void Adds_the_first_number_from_2_whose_code_no_category_has_ignoring_letter_case(
        string name,
        string[] existingCodes,
        string expected)
    {
        Assert.Equal(expected, MemberTypeCodePolicy.Derive(name, existingCodes));
    }

    [Fact]
    public void Cuts_the_first_result_so_that_a_three_digit_number_still_fits_in_10_characters()
    {
        var taken = new List<string> { "3BOOKMEMBE" };
        taken.AddRange(Enumerable.Range(2, 8).Select(number => $"3BOOKMEMB{number}"));
        taken.AddRange(Enumerable.Range(10, 90).Select(number => $"3BOOKMEM{number}"));

        Assert.Equal("3BOOKME100", MemberTypeCodePolicy.Derive("3-book member", taken));
    }
}
