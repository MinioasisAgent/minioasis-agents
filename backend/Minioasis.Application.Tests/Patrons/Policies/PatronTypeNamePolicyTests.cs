using Minioasis.Application.Patrons.Policies;
using Xunit;

namespace Minioasis.Application.Tests.Patrons.Policies;

/// <summary>
/// Whether a patron type already has a name (brief 004, part 3, "Add", step 1; behavior 8). The names are those of
/// the patron types as the list shows them (brief 003).
/// </summary>
public sealed class PatronTypeNamePolicyTests
{
    [Theory]
    [InlineData("3-book patron")]
    [InlineData("3-BOOK PATRON")]
    [InlineData("3-Book Patron")]
    [InlineData("  3-book patron  ")]
    [InlineData("\u00A03-book patron\t")]
    public void A_name_is_taken_when_it_equals_an_existing_name_after_trimming_and_ignoring_letter_case(string name)
    {
        Assert.True(PatronTypeNamePolicy.IsTaken(name, ["Adult", "3-book patron"]));
    }

    [Theory]
    [InlineData("3-book patron", "  3-book patron  ")]
    [InlineData("gold", "GOLD")]
    [InlineData("äpfel", "ÄPFEL")]
    public void Trims_and_ignores_the_letter_case_of_the_existing_name_too(string name, string existing)
    {
        Assert.True(PatronTypeNamePolicy.IsTaken(name, [existing]));
    }

    [Theory]
    [InlineData("3-book patrons")]
    [InlineData("3 book patron")]
    [InlineData("3-book  patron")]
    [InlineData("Gold")]
    public void A_name_that_differs_otherwise_is_not_taken(string name)
    {
        Assert.False(PatronTypeNamePolicy.IsTaken(name, ["Adult", "3-book patron"]));
    }

    [Fact]
    public void No_name_is_taken_when_there_is_no_patron_type()
    {
        Assert.False(PatronTypeNamePolicy.IsTaken("Adult", []));
    }
}
