using Minioasis.Application.Members.Policies;
using Xunit;

namespace Minioasis.Application.Tests.Members.Policies;

/// <summary>
/// Whether a member type already has a name (brief 004, part 3, "Add", step 1; behavior 8). The names are those of
/// the member types as the list shows them (brief 003).
/// </summary>
public sealed class MemberTypeNamePolicyTests
{
    [Theory]
    [InlineData("3-book member")]
    [InlineData("3-BOOK MEMBER")]
    [InlineData("3-Book Member")]
    [InlineData("  3-book member  ")]
    [InlineData("\u00A03-book member\t")]
    public void A_name_is_taken_when_it_equals_an_existing_name_after_trimming_and_ignoring_letter_case(string name)
    {
        Assert.True(MemberTypeNamePolicy.IsTaken(name, ["Adult", "3-book member"]));
    }

    [Theory]
    [InlineData("3-book member", "  3-book member  ")]
    [InlineData("gold", "GOLD")]
    [InlineData("äpfel", "ÄPFEL")]
    public void Trims_and_ignores_the_letter_case_of_the_existing_name_too(string name, string existing)
    {
        Assert.True(MemberTypeNamePolicy.IsTaken(name, [existing]));
    }

    [Theory]
    [InlineData("3-book members")]
    [InlineData("3 book member")]
    [InlineData("3-book  member")]
    [InlineData("Gold")]
    public void A_name_that_differs_otherwise_is_not_taken(string name)
    {
        Assert.False(MemberTypeNamePolicy.IsTaken(name, ["Adult", "3-book member"]));
    }

    [Fact]
    public void No_name_is_taken_when_there_is_no_member_type()
    {
        Assert.False(MemberTypeNamePolicy.IsTaken("Adult", []));
    }
}
