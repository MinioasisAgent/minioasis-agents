using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using Xunit;

namespace Minioasis.Koha.Tests.Fines.Adapters;

public sealed class KohaFineEstimateAdapterTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rule_7_reads_the_effective_rules_of_the_category_for_all_libraries_and_item_types()
    {
        using var host = new KohaTestHost(api: Answer(HttpStatusCode.OK,
            """[{"chargeperiod":"2","chargeperiod_charge_at":"1","context":{},"fine":"0.5","firstremind":"3","overduefinescap":"10"}]"""));

        var result = await Gateway(host).ReadFineRulesAsync("M 3", Token);

        Assert.Equal(new OverdueFineRules(0.5m, 3, 2, true, 10m, false), result.Value);
        Assert.Equal(
            "https://koha.test/api/v1/circulation_rules?effective=true&patron_category_id=M%203&library_id=*&item_type_id=*" +
            "&rules=fine,firstremind,chargeperiod,chargeperiod_charge_at,overduefinescap,cap_fine_to_replacement_price",
            Assert.Single(host.Api.Requests).Uri.AbsoluteUri);
    }

    [Fact]
    public async Task Rule_7_an_empty_rule_value_is_not_set()
    {
        using var host = new KohaTestHost(api: Answer(HttpStatusCode.OK,
            """[{"chargeperiod":"","chargeperiod_charge_at":"0","fine":null,"firstremind":"","overduefinescap":""}]"""));

        var result = await Gateway(host).ReadFineRulesAsync("M3", Token);

        Assert.Equal(new OverdueFineRules(0m, 0, null, false, 0m, false), result.Value);
    }

    /// <summary>The test Koha writes the rule as the string "1" (26.11, 2026-12-13); Koha reads it as Perl does.</summary>
    [Theory]
    [InlineData("\"1\"", true)]
    [InlineData("1", true)]
    [InlineData("\"0\"", false)]
    [InlineData("\"\"", false)]
    [InlineData("null", false)]
    public async Task Rule_031_6_reads_whether_the_fine_is_limited_to_the_copys_price(string value, bool expected)
    {
        using var host = new KohaTestHost(api: Answer(HttpStatusCode.OK,
            $$"""[{"cap_fine_to_replacement_price":{{value}},"chargeperiod":"1","chargeperiod_charge_at":"0","fine":"0.40","firstremind":"","overduefinescap":""}]"""));

        var result = await Gateway(host).ReadFineRulesAsync("3BOOKS", Token);

        Assert.Equal(new OverdueFineRules(0.4m, 0, 1, false, 0m, expected), result.Value);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("""[{"fine":"abc"}]""")]
    [InlineData("""[{"fine":"1","chargeperiod":"1.5"}]""")]
    public async Task Rules_that_cannot_be_used_are_an_invalid_response(string json)
    {
        using var host = new KohaTestHost(api: Answer(HttpStatusCode.OK, json));

        var result = await Gateway(host).ReadFineRulesAsync("M3", Token);

        Assert.Equal(FinesGatewayOutcome.InvalidResponse, result.Outcome);
    }

    [Theory]
    [InlineData("1", true)]
    [InlineData("0", false)]
    [InlineData("", false)]
    public async Task Reads_the_row_whose_name_is_exactly_fines_include_grace_period(string value, bool expected)
    {
        using var host = new KohaTestHost(api: Answer(HttpStatusCode.OK,
            $$"""[{"variable":"FinesIncludeGracePeriodX","value":"1"},{"variable":"FinesIncludeGracePeriod","value":"{{value}}"}]"""));

        var result = await Gateway(host).ReadFinesIncludeGracePeriodAsync(Token);

        Assert.Equal(expected, result.Value);
        Assert.Equal("https://koha.test/api/v1/sysprefs?variable=FinesIncludeGracePeriod", Assert.Single(host.Api.Requests).Uri.AbsoluteUri);
    }

    [Fact]
    public async Task A_missing_preference_is_an_invalid_response()
    {
        using var host = new KohaTestHost(api: Answer(HttpStatusCode.OK, """[{"variable":"FinesIncludeGracePeriodX","value":"1"}]"""));

        var result = await Gateway(host).ReadFinesIncludeGracePeriodAsync(Token);

        Assert.Equal(FinesGatewayOutcome.InvalidResponse, result.Outcome);
    }

    [Fact]
    public async Task Rule_7_reads_the_closed_days_of_the_configured_library()
    {
        using var host = new KohaTestHost(api: Answer(HttpStatusCode.OK, """["2026-12-06","2026-12-07"]"""));

        var result = await Gateway(host).ListClosedDaysAsync(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 11), Token);

        Assert.Equal([new DateOnly(2026, 12, 6), new DateOnly(2026, 12, 7)], result.Value!.Order());
        Assert.Equal(
            "https://koha.test/api/v1/libraries/MAIN/closed_dates?from=2026-12-01&to=2026-12-11",
            Assert.Single(host.Api.Requests).Uri.AbsoluteUri);
    }

    [Fact]
    public async Task Koha_unavailable_is_unavailable()
    {
        using var host = new KohaTestHost(api: Answer(HttpStatusCode.ServiceUnavailable, "{}"));

        var result = await Gateway(host).ListClosedDaysAsync(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 11), Token);

        Assert.Equal(FinesGatewayOutcome.Unavailable, result.Outcome);
    }

    private static IFineEstimateGateway Gateway(KohaTestHost host) => host.Resolve<IFineEstimateGateway>();

    private static Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> Answer(HttpStatusCode status, string json) =>
        (_, _) => Task.FromResult(KohaResponses.Json(status, json));
}
