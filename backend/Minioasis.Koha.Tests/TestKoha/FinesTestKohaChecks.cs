using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Requests;
using Minioasis.Application.Fines.UseCases;
using Minioasis.Application.Shared.Results;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The checks of brief 022 against the test Koha (TS-013): rules 2, 4, 5, 7, and 8. They run the use cases of
/// Application with the Koha integration, as Api does, and skip themselves when the five MINIOASIS_TEST_KOHA_*
/// variables are absent. They create patrons whose surname starts with CHECK022 in the patron type <c>FREE</c>, and
/// the charges with <c>POST /patrons/{id}/account/debits</c>, because the test Koha has <c>finesMode</c> off; the
/// clean-up pays what is left and deletes the patrons and the title. Koha's REST API ignores a due date sent with a
/// checkout, so no check can make a late loan; the estimate's reads are checked one by one instead.
/// </summary>
[Trait("Category", "TestKoha")]
public sealed class FinesTestKohaChecks
{
    private const string PatronType = "FREE";

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rules_002_and_008_list_the_charges_in_order_with_their_book_and_waive_and_pay_once()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var titles = new TestKohaTitles(client);
        var titleId = await titles.CreateRecordAsync("""[{"245":{"ind1":"0","ind2":"0","subfields":[{"a":"CHECK022 Fines title"}]}}]""");
        var itemId = await titles.CreateItemAsync(titleId, "TEST");
        var patron = await CreatePatronAsync(client, patrons);
        var manual = await AddDebitAsync(client, patron, "MANUAL", 3.5m);
        var overdue = await AddDebitAsync(client, patron, "OVERDUE", 1.25m, itemId);
        var enrolment = await AddDebitAsync(client, patron, "ACCOUNT", 3.5m);

        var fines = await host.Resolve<IGetPatronFinesUseCase>().ExecuteAsync(new GetPatronFinesRequest(Id(patron)), Cancellation);
        Assert.True(fines.IsSuccess, fines.Error?.Definition.Code);
        Assert.Equal((8.25m, 0m), (fines.Value.Owed, fines.Value.UnappliedCredit));
        Assert.Empty(fines.Value.LateBooks);

        var charges = await ChargesAsync(host, patron);
        Assert.Equal(3, charges.Value!.Total);
        Assert.Equal([Id(enrolment), Id(manual), Id(overdue)], charges.Value.Charges.Select(charge => charge.Id));
        Assert.Equal(["enrolment", "other", "overdue"], charges.Value.Charges.Select(charge => charge.Kind));
        var book = charges.Value.Charges[2];
        Assert.Equal((Id(itemId), "CHECK022 Fines title"), (book.ItemId, book.Title));
        Assert.False(string.IsNullOrEmpty(book.Barcode));

        var waived = await WaiveAsync(host, patron, overdue);
        Assert.True(waived.IsSuccess, waived.Error?.Definition.Code);
        var again = await WaiveAsync(host, patron, overdue);
        Assert.Equal("fines.already_settled", again.Error?.Definition.Code);

        var changed = await PayAsync(host, patron, 8.25m);
        Assert.Equal("fines.amount_changed", changed.Error?.Definition.Code);
        var paid = await PayAsync(host, patron, 7m);
        Assert.True(paid.IsSuccess, paid.Error?.Definition.Code);
        var repeated = await PayAsync(host, patron, 7m);
        Assert.Equal("fines.nothing_owed", repeated.Error?.Definition.Code);
        Assert.Equal(0m, await patrons.BalanceAsync(patron));

        var settled = await ChargesAsync(host, patron);
        Assert.All(settled.Value!.Charges, charge => Assert.Equal(0m, charge.Owed));
        var credits = await host.Resolve<IListPatronCreditsUseCase>()
            .ExecuteAsync(new ListPatronCreditsRequest(Id(patron), "1", "20"), Cancellation);
        Assert.Equal(2, credits.Value!.Total);
        Assert.Equal([("payment", 7m), ("waiver", 1.25m)], credits.Value.Credits.Select(credit => (credit.Kind, credit.Amount)));

        var writes = host.Api.Exchanges.Where(exchange => exchange.Method == HttpMethod.Post && exchange.Uri.AbsolutePath.EndsWith("/account/credits", StringComparison.Ordinal));
        Assert.Equal(2, writes.Count());
    }

    [Fact]
    public async Task Rule_005_koha_answers_404_for_another_patrons_charge_and_for_a_credit_and_nothing_is_waived()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var patron = await CreatePatronAsync(client, patrons);
        var other = await CreatePatronAsync(client, patrons);
        var othersCharge = await AddDebitAsync(client, other, "MANUAL", 2m);
        await AddDebitAsync(client, patron, "MANUAL", 1m);
        var paid = await PayAsync(host, patron, 1m);
        Assert.True(paid.IsSuccess, paid.Error?.Definition.Code);
        var credit = Assert.Single((await host.Resolve<IListPatronCreditsUseCase>()
            .ExecuteAsync(new ListPatronCreditsRequest(Id(patron), "1", "20"), Cancellation)).Value!.Credits);

        var ofAnother = await WaiveAsync(host, patron, othersCharge);
        var ofCredit = await WaiveAsync(host, patron, int.Parse(credit.Id, CultureInfo.InvariantCulture));

        Assert.Equal("fines.charge_not_found", ofAnother.Error?.Definition.Code);
        Assert.Equal("fines.charge_not_found", ofCredit.Error?.Definition.Code);
        Assert.Equal(2, host.Api.Exchanges.Count(exchange =>
            exchange.Method == HttpMethod.Get && exchange.Uri.AbsolutePath.Contains("/account/debits/", StringComparison.Ordinal)
            && exchange.Status == HttpStatusCode.NotFound));
        Assert.Equal(2m, await patrons.BalanceAsync(other));
    }

    [Fact]
    public async Task Rule_007_reads_the_fine_rules_the_grace_preference_and_365_days_of_closed_days()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        var gateway = host.Resolve<IFineEstimateGateway>();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var rules = await gateway.ReadFineRulesAsync("SPIKE", Cancellation);
        var grace = await gateway.ReadFinesIncludeGracePeriodAsync(Cancellation);
        var closed = await gateway.ListClosedDaysAsync(today.AddDays(-365), today, Cancellation);

        Assert.True(rules.IsRead, rules.Outcome.ToString());
        Assert.True(rules.Value.Fine > 0, "The test Koha's patron type SPIKE should charge a fine (koha-config.md, section 2).");
        Assert.True(grace.IsRead, grace.Outcome.ToString());
        Assert.True(grace.Value, "The test Koha has FinesIncludeGracePeriod 1 (koha-config.md, section 9).");
        Assert.True(closed.IsRead, closed.Outcome.ToString());
    }

    private static string Id(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static Task<ApplicationResult<Application.Fines.Responses.ChargePageResponse>> ChargesAsync(TestKohaHost host, int patron) =>
        host.Resolve<IListPatronChargesUseCase>().ExecuteAsync(new ListPatronChargesRequest(Id(patron), "1", "20"), Cancellation);

    private static Task<ApplicationResult<Application.Fines.Responses.FinesRecordedResponse>> PayAsync(TestKohaHost host, int patron, decimal amount) =>
        host.Resolve<IPayFinesUseCase>().ExecuteAsync(new PayFinesRequest(Id(patron), amount), Cancellation);

    private static Task<ApplicationResult<Application.Fines.Responses.FinesRecordedResponse>> WaiveAsync(TestKohaHost host, int patron, int charge) =>
        host.Resolve<IWaiveChargeUseCase>().ExecuteAsync(new WaiveChargeRequest(Id(patron), Id(charge)), Cancellation);

    private static async Task<int> CreatePatronAsync(HttpClient client, TestKohaPatrons patrons)
    {
        var body = new
        {
            firstname = "Fines",
            surname = $"CHECK022{TestKohaPatrons.Unique()}",
            category_id = PatronType,
            library_id = TestKohaHost.LibraryId,
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, "patrons") { Content = JsonContent.Create(body) };
        request.Headers.Add("x-confirm-not-duplicate", "1");
        using var response = await client.SendAsync(request, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var patronId = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("patron_id").GetInt32();
        patrons.Created(patronId);
        return patronId;
    }

    /// <summary>Adds a charge without the application. A second apart, so that Koha's dates order them.</summary>
    private static async Task<int> AddDebitAsync(HttpClient client, int patron, string type, decimal amount, int? itemId = null)
    {
        await Task.Delay(TimeSpan.FromSeconds(1.1), Cancellation);
        using var response = await client.PostAsJsonAsync(
            $"patrons/{patron}/account/debits",
            new Dictionary<string, object?>
            {
                ["type"] = type,
                ["amount"] = amount,
                ["library_id"] = TestKohaHost.LibraryId,
                ["item_id"] = itemId,
            }.Where(pair => pair.Value is not null).ToDictionary(),
            Cancellation);
        Assert.True(response.IsSuccessStatusCode, $"Koha answered {(int)response.StatusCode} to the debit.");
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("account_line_id").GetInt32();
    }
}
