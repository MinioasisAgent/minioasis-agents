using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.UseCases;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The checks of brief 004 against the test Koha (TS-013) for behaviors 1 and 12, of brief 028 for rule 6, and of
/// brief 051 for rules 2 and 3 with a type without a deposit, through the use cases, the adapters, and the application's
/// handlers, as Api resolves them.
/// </summary>
/// <remarks>
/// The checks create no category, because Koha's REST API cannot delete one (brief 004, part 4). They change only the
/// rules of the category <c>SPIKE</c>, which the maintainer keeps for them and which has no deposit, and set them back
/// to the values that <c>koha-config.md</c> records. They send their requests one after another, so that they cannot
/// store a rule twice (brief 004, part 6). The only rule they remove is the fine cap of <c>SPIKE</c>, which a save
/// removes because <c>SPIKE</c> has no deposit (brief 051, rule 2); for the same reason, a save leaves the price limit
/// <c>cap_fine_to_replacement_price</c> of <c>SPIKE</c> on. They skip themselves when the five
/// MINIOASIS_TEST_KOHA_* variables are absent.
/// </remarks>
[Trait("Category", "TestKoha")]
public sealed class PatronTypeTestKohaChecks
{
    /// <summary>The category that the maintainer keeps in the test Koha for these checks.</summary>
    private const string Category = "SPIKE";

    private const string RulesPath = "circulation_rules?effective=false";

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(60);

    /// <summary>The rules of <c>SPIKE</c> that <c>koha-config.md</c> records.</summary>
    private static readonly SetPatronTypeLimitsRequest Recorded = new(Category, 3, 21, 2, 14, 0.5m, 5, 3);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    [Fact]
    public async Task Behaviors_004_01_004_12_and_023_10_set_the_nine_rules_list_them_and_a_second_identical_change_leaves_them_unchanged()
    {
        using var host = new TestKohaHost(Settings());
        using var client = host.CreateApiClient();
        // Brief 028, rule 6: the fine per day stays as koha-config.md records it.
        var changed = new SetPatronTypeLimitsRequest(Category, 4, 7, 1, 5, 0.5m, 2, 4);

        try
        {
            var first = await RecordAsync(host, () => SetAsync(host, changed));
            Assert.True(first.Result.IsSuccess, $"Expected the change, got {first.Result.Error?.Definition.Code}.");
            AssertChangeExchanges(first.Exchanges);
            var stored = await StoredRuleAsync(client);
            AssertStored(stored, "4", "7", "1", "5", 0.5m);
            AssertStoredReservationRules(stored, "2", "4");

            var listed = await RecordAsync(host, () => ListAsync(host));
            AssertListExchanges(listed.Exchanges);
            Assert.True(listed.Result.IsSuccess, $"Expected the list, got {listed.Result.Error?.Definition.Code}.");
            var spike = Assert.Single(listed.Result.Value, type => type.Id == Category);
            Assert.Equal((4, 7, 1, 5, 0.5m), (spike.BookLimit, spike.LoanDays, spike.Renewals, spike.RenewalDays, spike.FinePerDay));
            Assert.Equal((2, 4), (spike.ReservationsAllowed, spike.PickupDays));
            Assert.Equal(((decimal?)null, (decimal?)null), (spike.FineCap, spike.FineCapToSet));
            Assert.Equal((true, true), (spike.FineStopsAtPrice, spike.FineStopsAtPriceToSet));
            Assert.Null(Text(stored, "overduefinescap"));
            AssertPriceLimit(stored, "1");
            Assert.Equal(12, spike.MembershipMonths);
            await AssertTypesWithoutRulesHaveNoLimitsAsync(client, listed.Result.Value);

            var second = await RecordAsync(host, () => SetAsync(host, changed));
            Assert.True(second.Result.IsSuccess, $"Expected the second change, got {second.Result.Error?.Definition.Code}.");
            Assert.Equal(stored.GetRawText(), (await StoredRuleAsync(client)).GetRawText());
            var listedAgain = await ListAsync(host);
            Assert.Equal(spike, Assert.Single(listedAgain.Value!, type => type.Id == Category));
        }
        finally
        {
            var restored = await SetAsync(host, Recorded);
            Assert.True(restored.IsSuccess, $"Restoring the rules of {Category} failed: {restored.Error?.Definition.Code}.");
        }

        AssertStored(await StoredRuleAsync(client), "3", "21", "2", "14", 0.5m);
        Assert.All(host.Api.Exchanges, exchange => Assert.Equal(HttpStatusCode.OK, exchange.Status));
    }

    [Fact]
    public async Task Rule_028_6_a_change_of_a_fine_that_koha_holds_is_refused_and_writes_nothing()
    {
        using var host = new TestKohaHost(Settings());
        using var client = host.CreateApiClient();
        var before = await StoredRuleAsync(client);
        Assert.Equal("0.5", Normalized(Text(before, "fine")));

        var refused = await RecordAsync(host, () => SetAsync(host, Recorded with { FinePerDay = 1.25m }));

        Assert.Equal("patron_types.fine_fixed", refused.Result.Error?.Definition.Code);
        Assert.Equal(["GET", "GET"], refused.Exchanges.Select(exchange => exchange.Method.Method));
        Assert.Equal(before.GetRawText(), (await StoredRuleAsync(client)).GetRawText());
    }

    [Fact]
    public async Task Rule_051_2_and_3_a_save_of_a_type_without_a_deposit_removes_the_fine_cap_of_its_own_rules_and_stops_its_fines_at_the_price()
    {
        using var host = new TestKohaHost(Settings());
        using var client = host.CreateApiClient();
        var categories = await host.Resolve<IListPatronCategoriesGateway>().ListPatronCategoriesAsync(Cancellation).WaitAsync(CheckLimit, Cancellation);
        Assert.Equal(0, Assert.Single(categories, category => category.Code == Category).DepositOrZero);

        try
        {
            // A cap of the type's own and the price limit off, written without the application, as the maintainer could
            // in Koha. Koha accepts cap_fine_to_replacement_price for one patron category.
            using (var written = await client.PutAsJsonAsync(
                "circulation_rules",
                new Dictionary<string, object>
                {
                    ["context"] = new Dictionary<string, string>
                    {
                        ["patron_category_id"] = Category,
                        ["library_id"] = "*",
                        ["item_type_id"] = "*",
                    },
                    ["overduefinescap"] = 5,
                    ["cap_fine_to_replacement_price"] = 0,
                },
                Cancellation))
            {
                Assert.Equal(HttpStatusCode.OK, written.StatusCode);
            }

            var held = await StoredRuleAsync(client);
            Assert.Equal("5", Normalized(Text(held, "overduefinescap")));
            AssertPriceLimit(held, "0");
            var listed = await ListAsync(host);
            Assert.True(listed.IsSuccess, $"Expected the list, got {listed.Error?.Definition.Code}.");
            var spike = Assert.Single(listed.Value!, type => type.Id == Category);
            Assert.Equal((5m, (decimal?)null), (spike.FineCap, spike.FineCapToSet));
            Assert.Equal((false, true), (spike.FineStopsAtPrice, spike.FineStopsAtPriceToSet));

            var saved = await SetAsync(host, Recorded);
            Assert.True(saved.IsSuccess, $"Expected the save, got {saved.Error?.Definition.Code}.");

            var stored = await StoredRuleAsync(client);
            Assert.Null(Text(stored, "overduefinescap"));
            AssertPriceLimit(stored, "1");
            AssertStored(stored, "3", "21", "2", "14", 0.5m);
            var listedAgain = await ListAsync(host);
            var savedSpike = Assert.Single(listedAgain.Value!, type => type.Id == Category);
            Assert.Equal(((decimal?)null, (decimal?)null), (savedSpike.FineCap, savedSpike.FineCapToSet));
            Assert.Equal((true, true), (savedSpike.FineStopsAtPrice, savedSpike.FineStopsAtPriceToSet));
        }
        finally
        {
            var restored = await SetAsync(host, Recorded);
            Assert.True(restored.IsSuccess, $"Restoring the rules of {Category} failed: {restored.Error?.Definition.Code}.");
        }
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>A fine as Koha stores it, such as <c>0.500000</c>, without its trailing zeros.</summary>
    private static string? Normalized(string? fine) =>
        fine is null ? null : decimal.Parse(fine, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture).ToString("0.######", CultureInfo.InvariantCulture);

    private TestKohaSettings Settings()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        return settings!;
    }

    private static Task<Minioasis.Application.Shared.Results.ApplicationResult<SetPatronTypeLimitsResponse>> SetAsync(
        TestKohaHost host,
        SetPatronTypeLimitsRequest request) =>
        host.Resolve<SetPatronTypeLimitsUseCase>().ExecuteAsync(request, Cancellation).WaitAsync(CheckLimit, Cancellation);

    private static Task<Minioasis.Application.Shared.Results.ApplicationResult<IReadOnlyList<PatronTypeResponse>>> ListAsync(
        TestKohaHost host) =>
        host.Resolve<ListPatronTypesUseCase>().ExecuteAsync(Cancellation).WaitAsync(CheckLimit, Cancellation);

    /// <summary>Runs <paramref name="action"/> and returns its result with the exchanges with Koha that it made.</summary>
    private static async Task<(T Result, IReadOnlyList<RecordingHandler.Exchange> Exchanges)> RecordAsync<T>(
        TestKohaHost host,
        Func<Task<T>> action)
    {
        var before = host.Api.Exchanges.Count;
        var result = await action();
        return (result, [.. host.Api.Exchanges.Skip(before)]);
    }

    /// <summary>
    /// A change reads the categories and the rules (brief 028, rule 6), then sends the nine rules, the fine cap, and the
    /// price limit with the context of the category.
    /// </summary>
    private static void AssertChangeExchanges(IReadOnlyList<RecordingHandler.Exchange> exchanges)
    {
        Assert.Equal(["GET", "GET", "PUT"], exchanges.Select(exchange => exchange.Method.Method));
        Assert.EndsWith("/patron_categories", exchanges[0].Uri.AbsolutePath, StringComparison.Ordinal);
        Assert.EndsWith("/circulation_rules", exchanges[1].Uri.AbsolutePath, StringComparison.Ordinal);
        Assert.EndsWith("/circulation_rules", exchanges[2].Uri.AbsolutePath, StringComparison.Ordinal);
        using var body = JsonDocument.Parse(exchanges[2].Body!);
        Assert.Equal(
            ["cap_fine_to_replacement_price", "chargeperiod", "context", "fine", "holds_pickup_period", "issuelength", "lengthunit", "maxissueqty", "overduefinescap", "renewalperiod", "renewalsallowed", "reservesallowed"],
            body.RootElement.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal));
        // Brief 051, rule 2: SPIKE has no deposit, so the save removes its own fine cap.
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("overduefinescap").ValueKind);
        Assert.Equal("1", body.RootElement.GetProperty("cap_fine_to_replacement_price").GetRawText());
        Assert.Equal(
            ["item_type_id:*", "library_id:*", $"patron_category_id:{Category}"],
            body.RootElement.GetProperty("context").EnumerateObject()
                .Select(property => $"{property.Name}:{property.Value.GetString()}")
                .Order(StringComparer.Ordinal));
    }

    /// <summary>The list reads the categories, then all rules with <c>effective=false</c>, no paging, and no body.</summary>
    private static void AssertListExchanges(IReadOnlyList<RecordingHandler.Exchange> exchanges)
    {
        Assert.Equal(["GET", "GET"], exchanges.Select(exchange => exchange.Method.Method));
        Assert.EndsWith("/patron_categories", exchanges[0].Uri.AbsolutePath, StringComparison.Ordinal);
        Assert.EndsWith("/circulation_rules", exchanges[1].Uri.AbsolutePath, StringComparison.Ordinal);
        Assert.Equal("?effective=false", exchanges[1].Uri.Query);
        Assert.Null(exchanges[1].Body);
    }

    /// <summary>
    /// A patron type for which Koha holds no rule entry of its own, for all libraries and all item types, has
    /// <c>null</c> for its seven limits and its two fine caps, and no price limit, whatever Koha's default rule holds.
    /// </summary>
    private static async Task AssertTypesWithoutRulesHaveNoLimitsAsync(HttpClient client, IReadOnlyList<PatronTypeResponse> types)
    {
        var entries = await RawRulesAsync(client);
        var withRules = entries
            .Select(entry => entry.GetProperty("context"))
            .Where(context => Text(context, "library_id") == "*" && Text(context, "item_type_id") == "*")
            .Select(context => Text(context, "patron_category_id"))
            .ToHashSet(StringComparer.Ordinal);

        Assert.Contains("*", withRules);
        Assert.All(
            types.Where(type => !withRules.Contains(type.Id)),
            type => Assert.Equal(
                (null, null, null, null, null, null, null, null, null),
                (type.BookLimit, type.LoanDays, type.Renewals, type.RenewalDays, type.FinePerDay, type.FineCap, type.FineCapToSet, type.ReservationsAllowed, type.PickupDays)));
        Assert.All(types.Where(type => !withRules.Contains(type.Id)), type => Assert.False(type.FineStopsAtPrice));
    }

    /// <summary>
    /// The price limit <c>cap_fine_to_replacement_price</c> of the entry, which the test Koha returns as a JSON string
    /// (brief 051, rule 3).
    /// </summary>
    private static void AssertPriceLimit(JsonElement entry, string expected)
    {
        var value = entry.GetProperty("cap_fine_to_replacement_price");
        Assert.Equal((JsonValueKind.String, expected), (value.ValueKind, value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText()));
    }

    /// <summary>The rule entry of <c>SPIKE</c> for all libraries and all item types, as Koha holds it.</summary>
    private static async Task<JsonElement> StoredRuleAsync(HttpClient client)
    {
        var entries = await RawRulesAsync(client);
        return Assert.Single(entries, entry =>
        {
            var context = entry.GetProperty("context");
            return Text(context, "patron_category_id") == Category
                && Text(context, "library_id") == "*"
                && Text(context, "item_type_id") == "*";
        });
    }

    private static void AssertStored(JsonElement entry, string bookLimit, string loanDays, string renewals, string renewalDays, decimal fine)
    {
        Assert.Equal(bookLimit, Text(entry, "maxissueqty"));
        Assert.Equal(loanDays, Text(entry, "issuelength"));
        Assert.Equal("days", Text(entry, "lengthunit"));
        Assert.Equal(renewals, Text(entry, "renewalsallowed"));
        Assert.Equal(renewalDays, Text(entry, "renewalperiod"));
        Assert.Equal(fine, decimal.Parse(Text(entry, "fine")!, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture));
        Assert.Equal("1", Text(entry, "chargeperiod"));
    }

    private static void AssertStoredReservationRules(JsonElement entry, string reservations, string pickupDays)
    {
        Assert.Equal(reservations, Text(entry, "reservesallowed"));
        Assert.Equal(pickupDays, Text(entry, "holds_pickup_period"));
    }

    private static async Task<IReadOnlyList<JsonElement>> RawRulesAsync(HttpClient client)
    {
        using var response = await client.GetAsync(RulesPath, Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        return [.. list.EnumerateArray()];
    }

    /// <summary>A value as text: a string as it is, a number by its JSON text, anything else null.</summary>
    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value)
            ? value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Number => value.GetRawText(),
                _ => null,
            }
            : null;
}
