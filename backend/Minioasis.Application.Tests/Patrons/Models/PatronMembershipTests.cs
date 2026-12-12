using Minioasis.Application.Patrons.Models;
using Xunit;

namespace Minioasis.Application.Tests.Patrons.Models;

/// <summary>Brief 028, rule 1, with the examples of part 2, step 1, and rules 2 and 5 for a length that is not usable.</summary>
public sealed class PatronMembershipTests
{
    private static readonly DateOnly Start = new(2026, 12, 12);

    [Fact]
    public void A_month_is_30_days_with_both_ends_included()
    {
        Assert.Equal(new PatronMembership(Start, new DateOnly(2027, 1, 10)), PatronMembership.StartingOn(Start, 1));
    }

    [Fact]
    public void A_year_is_365_days_with_both_ends_included()
    {
        Assert.Equal(new PatronMembership(Start, new DateOnly(2027, 12, 11)), PatronMembership.StartingOn(Start, 12));
    }

    [Fact]
    public void A_year_that_holds_29_february_still_ends_after_365_days()
    {
        var start = new DateOnly(2028, 1, 1);

        Assert.Equal(new DateOnly(2028, 12, 30), PatronMembership.StartingOn(start, 12)!.ExpiryDate);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(6)]
    [InlineData(11)]
    [InlineData(24)]
    public void Any_other_length_is_not_usable(int? months)
    {
        Assert.Null(PatronMembership.StartingOn(Start, months));
    }
}
