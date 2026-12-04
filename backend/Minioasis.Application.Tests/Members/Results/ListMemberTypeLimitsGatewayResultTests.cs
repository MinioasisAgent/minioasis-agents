using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Results;
using Xunit;

namespace Minioasis.Application.Tests.Members.Results;

public sealed class ListMemberTypeLimitsGatewayResultTests
{
    [Fact]
    public void A_listed_result_holds_the_limits_by_code()
    {
        var limits = new Dictionary<string, StoredMemberTypeLimits>(StringComparer.Ordinal)
        {
            ["GOLD"] = new(3, 21, 2, 14, 0.5m),
        };

        var result = ListMemberTypeLimitsGatewayResult.Listed(limits);

        Assert.True(result.IsListed);
        Assert.Equal(ListMemberTypeLimitsOutcome.Listed, result.Outcome);
        Assert.Same(limits, result.LimitsByCode);
    }

    [Theory]
    [InlineData(ListMemberTypeLimitsOutcome.AuthenticationFailed)]
    [InlineData(ListMemberTypeLimitsOutcome.InvalidResponse)]
    [InlineData(ListMemberTypeLimitsOutcome.Unavailable)]
    public void A_failed_result_holds_its_outcome_and_no_limits(ListMemberTypeLimitsOutcome outcome)
    {
        var result = ListMemberTypeLimitsGatewayResult.Failed(outcome);

        Assert.False(result.IsListed);
        Assert.Equal(outcome, result.Outcome);
        Assert.Null(result.LimitsByCode);
    }

    [Theory]
    [InlineData(ListMemberTypeLimitsOutcome.Listed)]
    [InlineData((ListMemberTypeLimitsOutcome)0)]
    [InlineData((ListMemberTypeLimitsOutcome)99)]
    public void A_failure_needs_a_failure_outcome(ListMemberTypeLimitsOutcome outcome)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ListMemberTypeLimitsGatewayResult.Failed(outcome));
    }

    [Fact]
    public void A_listed_result_needs_the_limits()
    {
        Assert.Throws<ArgumentNullException>(() => ListMemberTypeLimitsGatewayResult.Listed(null!));
    }

    [Fact]
    public void Not_set_has_no_value_for_any_limit()
    {
        Assert.Equal(new StoredMemberTypeLimits(null, null, null, null, null), StoredMemberTypeLimits.NotSet);
    }
}
