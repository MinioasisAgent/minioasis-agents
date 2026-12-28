using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.Responses;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Renewals.Abstractions;
using Minioasis.Application.Renewals.Errors;
using Minioasis.Application.Renewals.Outcomes;
using Minioasis.Application.Renewals.Requests;
using Minioasis.Application.Renewals.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The checks of brief 021 against the test Koha (TS-013): a renewal that moves the due date and raises the renewal
/// count, a renewal by barcode, rule 5 for a returned loan, rule 6 for Koha's <c>too_many</c> and <c>too_soon</c>, rule
/// 10, and decision 7. They run the use cases of Application with the Koha integration, as Api does. Each check creates
/// its own patron of the patron type <c>FREE</c> and its own items, returns what it checked out, and deletes them all.
/// They skip themselves when the five MINIOASIS_TEST_KOHA_* variables are absent.
/// </summary>
/// <remarks>
/// The checks set "No renewal before", the number of renewals, and the renewal days in Koha's default circulation rule,
/// and put back the values that they found. <c>FREE</c> must hold none of these three rules itself, because its own value,
/// even a blank one, would hide the default. Koha's REST API can read a system preference but cannot change one, so the
/// checks read <c>ManualRenewalPeriodBase</c> and <c>NoRenewalBeforePrecision</c> and expect what the found values mean.
/// Decision 7 is therefore proven only when the test Koha holds the values of <c>koha-config.md</c>, "now" and "date".
/// </remarks>
[Trait("Category", "TestKoha")]
[Collection(DefaultRuleCollection.Name)]
public sealed class RenewalTestKohaChecks(ITestOutputHelper output)
{
    /// <summary>The patron type with no enrolment fee that the test Koha keeps for the checks (<c>koha-config.md</c>).</summary>
    private const string PatronType = "FREE";

    /// <summary>The number of renewals that the checks allow.</summary>
    private const int RenewalsAllowed = 2;

    /// <summary>
    /// The renewal days that the checks set. They are more than the loan days of <see cref="PatronType"/>, so that a
    /// renewal on the day of the check-out moves the due date later even when Koha counts from the day of the renewal.
    /// </summary>
    private const int RenewalDays = 28;

    /// <summary>A "No renewal before" that is longer than any loan of these checks, so that no renewal is too soon.</summary>
    private const int AnyDay = 365;

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    [Fact]
    public async Task Rules_021_6_8_9_and_10_renew_until_kohas_limit_and_list_the_limit_of_the_patrons_type()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var record = await TestKohaRecord.CreateAsync(client, Cancellation);
        await using var returns = new TestKohaReturns(client);
        returns.CheckedOut(record.ItemId);
        await using var rule = await DefaultRule.ReadAsync(client);
        await rule.SetAsync(AnyDay);
        var patron = await CreatePatronAsync(client, patrons);
        await CheckOutAsync(client, patron, record.ItemId);

        // Rule 10: the limit is the value of Koha's effective rule for the patron's category.
        var listed = await ListAsync(host, patron);
        var effective = await EffectiveRuleAsync(client, "renewalsallowed");
        Assert.Equal(int.Parse(effective, NumberStyles.None, CultureInfo.InvariantCulture), listed.RenewalsAllowed);
        Assert.Equal(RenewalsAllowed, listed.RenewalsAllowed);
        var before = Assert.Single(listed.Loans);
        Assert.Equal(0, before.Renewals);

        // Rules 8 and 9: a renewal moves the due date and raises the renewal count, as Koha records them.
        var renewed = await RenewAsync(host, patron, record.ItemId.ToString(CultureInfo.InvariantCulture));
        Assert.True(renewed.IsSuccess, $"Expected a renewal, got {renewed.Error?.Definition.Code}.");
        Assert.True(renewed.Value.DueDate > before.DueDate, $"Expected a due date after {before.DueDate}, got {renewed.Value.DueDate}.");
        Assert.Equal(1, renewed.Value.Renewals);
        Assert.Equal(before with
        {
            DueDate = renewed.Value.DueDate,
            Renewals = 1
        }, renewed.Value);
        var raw = Assert.Single(await RawCheckoutsAsync(client, patron));
        Assert.Equal(1, raw.GetProperty("renewals_count").GetInt32());
        Assert.Equal(
            DateOnly.ParseExact(raw.GetProperty("due_date").GetString()![..10], "yyyy-MM-dd", CultureInfo.InvariantCulture),
            renewed.Value.DueDate);
        Assert.Equal(renewed.Value, Assert.Single((await ListAsync(host, patron)).Loans));

        // Rule 6: once the loan has been renewed as often as the limit allows, Koha refuses with too_many.
        for (var count = 2; count <= RenewalsAllowed; count++)
        {
            var again = await RenewAsync(host, patron, record.ItemId.ToString(CultureInfo.InvariantCulture));
            Assert.True(again.IsSuccess, $"Expected renewal {count} of {RenewalsAllowed}, got {again.Error?.Definition.Code}.");
            Assert.Equal(count, again.Value.Renewals);
        }

        AssertError(await RenewAsync(host, patron, record.ItemId.ToString(CultureInfo.InvariantCulture)), RenewalErrorDefinitions.LimitReached);
        Assert.Equal(RenewalsAllowed, Assert.Single(await RawCheckoutsAsync(client, patron)).GetProperty("renewals_count").GetInt32());
    }

    [Fact]
    public async Task Rules_021_3_and_5_renew_by_barcode_and_refuse_a_returned_loan()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var record = await TestKohaRecord.CreateAsync(client, Cancellation);
        await using var returns = new TestKohaReturns(client);
        returns.CheckedOut(record.ItemId);
        await using var rule = await DefaultRule.ReadAsync(client);
        await rule.SetAsync(AnyDay);
        var patron = await CreatePatronAsync(client, patrons);
        await CheckOutAsync(client, patron, record.ItemId);
        var checkoutId = Assert.Single(await RawCheckoutsAsync(client, patron)).GetProperty("checkout_id").GetInt32();

        // Rule 3: the barcode in lower case and with white space around it finds the item, and its loan is renewed.
        var renewed = await host.Resolve<RenewLoanByBarcodeUseCase>()
            .ExecuteAsync(
                new RenewLoanByBarcodeRequest(patron.ToString(CultureInfo.InvariantCulture), $"  {record.Barcode.ToLowerInvariant()} "),
                Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(renewed.IsSuccess, $"Expected a renewal, got {renewed.Error?.Definition.Code}.");
        Assert.Equal(record.ItemId.ToString(CultureInfo.InvariantCulture), renewed.Value.ItemId);
        Assert.Equal(record.Barcode, renewed.Value.Barcode);
        Assert.Equal(1, renewed.Value.Renewals);

        // Rule 5: once the book is returned, the patron has no loan of it, and Koha answers 404 to a renewal of the
        // checkout that the patron had.
        await returns.ReturnAsync(record.ItemId);
        AssertError(await RenewAsync(host, patron, record.ItemId.ToString(CultureInfo.InvariantCulture)), RenewalErrorDefinitions.NotOnLoan);
        var direct = await host.Resolve<IRenewLoanGateway>()
            .RenewLoanAsync(LoanId.TryCreate(checkoutId, out var loanId) ? loanId : throw new InvalidOperationException(), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.Equal(RenewLoanOutcome.NotOnLoan, direct.Outcome);
    }

    [Fact]
    public async Task Rule_021_6_and_decision_7_refuse_a_renewal_that_is_too_soon_and_renew_inside_the_last_days()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var record = await TestKohaRecord.CreateAsync(client, Cancellation);
        await using var returns = new TestKohaReturns(client);
        returns.CheckedOut(record.ItemId);
        await using var rule = await DefaultRule.ReadAsync(client);
        var periodBase = await PreferenceAsync(client, "ManualRenewalPeriodBase");
        var precision = await PreferenceAsync(client, "NoRenewalBeforePrecision");
        output.WriteLine($"The test Koha holds ManualRenewalPeriodBase \"{periodBase}\" and NoRenewalBeforePrecision \"{precision}\".");
        var patron = await CreatePatronAsync(client, patrons);
        await CheckOutAsync(client, patron, record.ItemId);
        var itemId = record.ItemId.ToString(CultureInfo.InvariantCulture);
        var before = Assert.Single((await ListAsync(host, patron)).Loans);
        var daysLeft = before.DueDate.DayNumber - TestKohaHost.Today.DayNumber;
        Assert.InRange(daysLeft, 2, RenewalDays - 1);

        // Rule 6: the loan is due one day later than the number of days, so Koha refuses, and the loan is unchanged.
        await rule.SetAsync(daysLeft - 1);
        Assert.Equal($"{daysLeft - 1}", await EffectiveRuleAsync(client, "norenewalbefore"));
        AssertError(await RenewAsync(host, patron, itemId), RenewalErrorDefinitions.TooSoon);
        Assert.Equal(0, Assert.Single(await RawCheckoutsAsync(client, patron)).GetProperty("renewals_count").GetInt32());
        Assert.Equal(before, Assert.Single((await ListAsync(host, patron)).Loans));

        // Decision 7: the renewal succeeds on the first day that the number of days allows. With "date", that is the day
        // that lies the number of days before the due date. With "exact_time", Koha counts from the time of day of the due
        // date, 23:59, so one day more is needed.
        await rule.SetAsync(precision == "date" ? daysLeft : daysLeft + 1);
        var renewalDay = TestKohaHost.Today;
        var renewed = await RenewAsync(host, patron, itemId);
        Assert.True(renewed.IsSuccess, $"Expected a renewal, got {renewed.Error?.Definition.Code}.");
        Assert.Equal(1, renewed.Value.Renewals);
        var countedFrom = periodBase switch
        {
            "now" => renewalDay,
            "date_due" => before.DueDate,
            _ => throw new InvalidOperationException($"The test Koha holds an unknown ManualRenewalPeriodBase, \"{periodBase}\"."),
        };
        Assert.Equal(await NextOpenDayAsync(client, countedFrom.AddDays(RenewalDays)), renewed.Value.DueDate);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static void AssertError<TResponse>(ApplicationResult<TResponse> result, ApplicationErrorDefinition expected)
        where TResponse : class =>
        Assert.True(
            !result.IsSuccess && ReferenceEquals(expected, result.Error.Definition),
            $"Expected {expected.Code}, got {(result.IsSuccess ? "success" : result.Error.Definition.Code)}.");

    private static Task<ApplicationResult<LoanResponse>> RenewAsync(TestKohaHost host, int patronId, string itemId) =>
        host.Resolve<RenewLoanUseCase>()
            .ExecuteAsync(new RenewLoanRequest(patronId.ToString(CultureInfo.InvariantCulture), itemId), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    private static async Task<PatronLoansResponse> ListAsync(TestKohaHost host, int patronId)
    {
        var result = await host.Resolve<ListPatronLoansUseCase>()
            .ExecuteAsync(new ListPatronLoansRequest(patronId.ToString(CultureInfo.InvariantCulture)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected the loans, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    /// <summary>One of Koha's effective rules for <see cref="PatronType"/>, read without the application.</summary>
    private static async Task<string> EffectiveRuleAsync(HttpClient client, string name)
    {
        using var response = await client.GetAsync($"circulation_rules?patron_category_id={PatronType}&rules={name}", Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var entry = Assert.Single((await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).EnumerateArray());
        Assert.Equal("*", entry.GetProperty("context").GetProperty("patron_category_id").GetString());
        return entry.GetProperty(name).GetString()!;
    }

    /// <summary>The value of a system preference, read with <c>listSysprefs</c>, without the application.</summary>
    private static async Task<string> PreferenceAsync(HttpClient client, string name)
    {
        using var response = await client.GetAsync($"sysprefs?variable={name}&_match=exact", Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var preference = Assert.Single((await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).EnumerateArray());
        return preference.GetProperty("value").GetString()!;
    }

    /// <summary>
    /// The day itself, or the next day on which the library is open, as Koha moves a due date with <c>useDaysMode</c>
    /// "Datedue" (<c>koha-config.md</c>).
    /// </summary>
    private static async Task<DateOnly> NextOpenDayAsync(HttpClient client, DateOnly day)
    {
        using var response = await client.GetAsync(
            $"libraries/{TestKohaHost.LibraryId}/closed_dates?from={day:yyyy-MM-dd}&to={day.AddDays(60):yyyy-MM-dd}",
            Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var closed = await response.Content.ReadFromJsonAsync<HashSet<DateOnly>>(Cancellation);
        while (closed!.Contains(day))
        {
            day = day.AddDays(1);
        }

        return day;
    }

    /// <summary>Koha's own record of the patron's current checkouts, read without the application.</summary>
    private static async Task<IReadOnlyList<JsonElement>> RawCheckoutsAsync(HttpClient client, int patronId)
    {
        using var response = await client.GetAsync($"patrons/{patronId}/checkouts?_per_page=-1", Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        return [.. list.EnumerateArray()];
    }

    /// <summary>Checks the item out to the patron with <c>addCheckout</c>, without the application.</summary>
    private static async Task CheckOutAsync(HttpClient client, int patronId, int itemId)
    {
        using var response = await client.PostAsJsonAsync("checkouts", new
        {
            item_id = itemId,
            patron_id = patronId
        }, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    /// <summary>Creates a patron of the patron type <see cref="PatronType"/> with <c>addPatron</c>, and records it for the clean-up.</summary>
    private static async Task<int> CreatePatronAsync(HttpClient client, TestKohaPatrons patrons)
    {
        var body = new
        {
            firstname = "Renewal",
            surname = $"MORENEW{TestKohaPatrons.Unique()}",
            category_id = PatronType,
            library_id = TestKohaHost.LibraryId,
            expiry_date = "2099-12-31",
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, "patrons") { Content = JsonContent.Create(body) };
        request.Headers.Add("x-confirm-not-duplicate", "1");
        using var response = await client.SendAsync(request, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var patronId = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("patron_id").GetInt32();
        patrons.Created(patronId);
        return patronId;
    }

    /// <summary>
    /// The three rules that the checks set in Koha's default circulation rule. The clean-up puts back the values that
    /// Koha held before, also after a failed assertion, and fails the check when Koha does not hold them again.
    /// </summary>
    private sealed class DefaultRule : IAsyncDisposable
    {
        private readonly HttpClient client;
        private readonly (string? NoRenewalBefore, string? RenewalsAllowed, string? RenewalDays) found;

        private DefaultRule(HttpClient client, (string? NoRenewalBefore, string? RenewalsAllowed, string? RenewalDays) found)
        {
            this.client = client;
            this.found = found;
        }

        /// <summary>Reads the values to put back, and changes nothing.</summary>
        public static async Task<DefaultRule> ReadAsync(HttpClient client) => new(client, await StoredAsync(client));

        /// <summary>
        /// Sets "No renewal before" to <paramref name="noRenewalBefore"/> days, with <see cref="RenewalsAllowed"/> and
        /// <see cref="RenewalDays"/>.
        /// </summary>
        public Task SetAsync(int noRenewalBefore) =>
            WriteAsync((
                noRenewalBefore.ToString(CultureInfo.InvariantCulture),
                RenewalsAllowed.ToString(CultureInfo.InvariantCulture),
                RenewalDays.ToString(CultureInfo.InvariantCulture)));

        public async ValueTask DisposeAsync()
        {
            await WriteAsync(found);
            Assert.Equal(found, await StoredAsync(client));
        }

        /// <summary>Writes the three rules with <c>setCirculationRules</c>. A <c>null</c> removes the rule.</summary>
        private async Task WriteAsync((string? NoRenewalBefore, string? RenewalsAllowed, string? RenewalDays) values)
        {
            using var response = await client.PutAsJsonAsync(
                "circulation_rules",
                new
                {
                    context = new
                    {
                        patron_category_id = "*",
                        library_id = "*",
                        item_type_id = "*"
                    },
                    norenewalbefore = values.NoRenewalBefore,
                    renewalsallowed = values.RenewalsAllowed,
                    renewalperiod = values.RenewalDays,
                },
                CancellationToken.None);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        /// <summary>The three rules as the default entry holds them, or <c>null</c> for each one that it does not hold.</summary>
        private static async Task<(string? NoRenewalBefore, string? RenewalsAllowed, string? RenewalDays)> StoredAsync(HttpClient client)
        {
            using var response = await client.GetAsync("circulation_rules?effective=false", CancellationToken.None);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var entries = await response.Content.ReadFromJsonAsync<JsonElement>(CancellationToken.None);
            var entry = entries.EnumerateArray().SingleOrDefault(candidate =>
                candidate.GetProperty("context").EnumerateObject().All(property => property.Value.GetString() == "*"));
            return entry.ValueKind == JsonValueKind.Undefined
                ? (null, null, null)
                : (entry.GetProperty("norenewalbefore").GetString(),
                    entry.GetProperty("renewalsallowed").GetString(),
                    entry.GetProperty("renewalperiod").GetString());
        }
    }
}
