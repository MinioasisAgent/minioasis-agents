using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Koha.Members.Adapters;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;
using System.Net;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The check of brief 004 against the test Koha (TS-013) for the rules part of behaviors 1 and 12: the adapter sets
/// the seven rules of the category <c>SPIKE</c>, reads them back, sets them a second time identically, and finally
/// sets them back to the values that <c>koha-config.md</c>, section 3, records.
/// </summary>
/// <remarks>
/// The check creates no category, because Koha's REST API cannot delete one (brief 004, part 4). It sends its rule
/// requests one after another and never removes a rule, so that it cannot store a rule twice (brief 004, part 6).
/// It skips itself when the five MINIOASIS_TEST_KOHA_* variables are absent.
/// </remarks>
[Trait("Category", "TestKoha")]
public sealed class MemberTypeLimitsChecks
{
    /// <summary>The category that the maintainer keeps in the test Koha for these checks.</summary>
    private const string Category = "SPIKE";

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(60);

    /// <summary>The rules of <c>SPIKE</c> that <c>koha-config.md</c>, section 3, records.</summary>
    private static readonly StoredMemberTypeLimits Recorded = new(3, 21, 2, 14, 0.5m);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    [Fact]
    public async Task Behaviors_01_and_12_set_the_seven_rules_read_them_back_and_a_second_identical_set_changes_nothing()
    {
        var current = Settings();
        using var host = new TestKohaHost(current);
        var adapter = CreateAdapter(host, current);
        var changed = Limits("4", "7", "1", "5", "1.25");

        try
        {
            Assert.Equal(SetMemberTypeLimitsOutcome.Set, await SetAsync(adapter, changed));
            var first = await ReadAsync(adapter);

            Assert.Equal(SetMemberTypeLimitsOutcome.Set, await SetAsync(adapter, changed));
            var second = await ReadAsync(adapter);

            Assert.Equal(new StoredMemberTypeLimits(4, 7, 1, 5, 1.25m), first);
            Assert.Equal(first, second);
        }
        finally
        {
            Assert.Equal(
                SetMemberTypeLimitsOutcome.Set,
                await SetAsync(adapter, Limits("3", "21", "2", "14", "0.5")));
        }

        Assert.Equal(Recorded, await ReadAsync(adapter));
        Assert.All(host.Api.Exchanges, exchange => Assert.Equal(HttpStatusCode.OK, exchange.Status));
        Assert.Equal(
            ["PUT", "GET", "PUT", "GET", "PUT", "GET"],
            host.Api.Exchanges.Select(exchange => exchange.Method.Method));
        Assert.All(
            host.Api.Exchanges.Where(exchange => exchange.Method == HttpMethod.Get),
            exchange => Assert.Equal("/api/v1/circulation_rules?effective=false", exchange.Uri.PathAndQuery));
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private TestKohaSettings Settings()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        return settings!;
    }

    /// <summary>
    /// The adapter on the test Koha host's client, which carries the application's handlers, the Cloudflare Access
    /// headers, and the recording.
    /// </summary>
    private static KohaMemberTypeLimitsAdapter CreateAdapter(TestKohaHost host, TestKohaSettings current) =>
        new(
            new HostClientFactory(host),
            Options.Create(new KohaOptions { BaseUrl = current.BaseUrl }),
            NullLogger<KohaMemberTypeLimitsAdapter>.Instance);

    private static Task<SetMemberTypeLimitsOutcome> SetAsync(KohaMemberTypeLimitsAdapter adapter, MemberTypeLimits limits) =>
        adapter.SetMemberTypeLimitsAsync(Category, limits, Cancellation).WaitAsync(CheckLimit, Cancellation);

    private static async Task<StoredMemberTypeLimits> ReadAsync(KohaMemberTypeLimitsAdapter adapter)
    {
        var result = await adapter.ListMemberTypeLimitsAsync(Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsListed, $"Expected the rules, got {result.Outcome}.");
        Assert.True(result.LimitsByCode.TryGetValue(Category, out var limits), $"The test Koha holds no rules of its own for {Category}.");
        return limits;
    }

    private static MemberTypeLimits Limits(string bookLimit, string loanDays, string renewals, string renewalDays, string finePerDay)
    {
        Assert.True(MemberTypeLimits.TryCreate(bookLimit, loanDays, renewals, renewalDays, finePerDay, out var limits, out _));
        return limits;
    }

    /// <summary>Hands the adapter the test Koha host's API client, the only client that the adapter asks for.</summary>
    private sealed class HostClientFactory(TestKohaHost host) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name)
        {
            Assert.Equal(KohaClientNames.Api, name);
            return host.CreateApiClient();
        }
    }
}
