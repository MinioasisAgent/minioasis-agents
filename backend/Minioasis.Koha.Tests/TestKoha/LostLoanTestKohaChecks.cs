using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.LostLoans.Requests;
using Minioasis.Application.LostLoans.Responses;
using Minioasis.Application.LostLoans.UseCases;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.UseCases;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The checks of brief 039, rules 2 to 5, against the test Koha (TS-013). They run the use cases of Application with
/// the Koha integration, as Api does, with the multiple <see cref="TestKohaHost.LostBookPriceMultiple"/>, and skip
/// themselves when the five MINIOASIS_TEST_KOHA_* variables are absent. Each creates a title with a copy, patrons whose
/// surname starts with CHECK039 in the patron type <c>FREE</c>, and a loan made with Koha's <c>addCheckout</c>; the
/// clean-up returns the books, removes the reservation, pays what is left, and deletes the patrons and the titles. The
/// late fine is added by hand with the loan's <c>checkout_id</c>, as brief 037's check adds it, because Koha's REST API
/// cannot make a late loan. Koha removes such a fine at the return of a loan that is not late, so these checks cannot
/// show that a late fine stays owed after write B (decision 1).
/// </summary>
[Trait("Category", "TestKoha")]
public sealed class LostLoanTestKohaChecks
{
    private const string PatronType = "FREE";

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rules_039_2_to_5_charge_the_multiple_end_the_loan_mark_the_copy_lost_keep_the_fine_and_found_removes_the_charge()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var titles = new TestKohaTitles(client);
        await using var returns = new TestKohaReturns(client);
        var titleId = await titles.CreateRecordAsync("""[{"245":{"ind1":"0","ind2":"0","subfields":[{"a":"CHECK039 Lost loan title"}]}}]""");
        var itemId = await CreatePricedItemAsync(client, titleId, 12.34m);
        var patron = await CreatePatronAsync(client, patrons);
        returns.CheckedOut(itemId);
        var checkoutId = await LendAsync(client, patron, itemId);
        var fine = await AddDebitAsync(client, patron, "OVERDUE", 1.5m, itemId, checkoutId);

        // Part 3: the loan carries its lost charge, 12.34 x 2.
        var loans = await host.Resolve<ListPatronLoansUseCase>().ExecuteAsync(new ListPatronLoansRequest(Id(patron)), Cancellation);
        Assert.True(loans.IsSuccess, loans.Error?.Definition.Code);
        Assert.Equal(24.68m, Assert.Single(loans.Value.Loans).LostCharge);

        var before = host.Api.Exchanges.Count;
        var marked = await MarkLostAsync(host, patron, itemId);

        Assert.True(marked.IsSuccess, marked.Error?.Definition.Code);
        Assert.Equal(
            ["POST /api/v1/patrons/" + Id(patron) + "/account/debits", "POST /api/v1/checkins", $"PUT /api/v1/biblios/{titleId}/items/{itemId}"],
            Writes(host, before));
        Assert.Equal(0, (await CheckoutsAsync(client, patron)).GetArrayLength());
        Assert.Equal(1, (await ItemAsync(client, itemId)).GetProperty("lost_status").GetInt32());
        var debits = await DebitsAsync(client, patron);
        var lost = Assert.Single(debits, debit => debit.GetProperty("type").GetString() == "LOST");
        Assert.Equal((24.68m, 24.68m), (lost.GetProperty("amount").GetDecimal(), lost.GetProperty("amount_outstanding").GetDecimal()));
        Assert.Equal(checkoutId, lost.GetProperty("old_checkout_id").GetInt32());
        Assert.Equal(itemId, lost.GetProperty("item_id").GetInt32());

        // The fine of a loan that is not late cannot outlive the return: Koha recalculates it at the return and removes
        // it, because the loan is not overdue (test Koha, 26.11, 2026-12-20). So this check cannot show that a late
        // fine stays owed (decision 1); it shows that the lost charge does not depend on it.
        Assert.DoesNotContain(debits, debit => debit.GetProperty("account_line_id").GetInt32() == fine);

        // Rule 2: the loan has ended, so a repeat is refused and writes nothing.
        before = host.Api.Exchanges.Count;
        var repeated = await MarkLostAsync(host, patron, itemId);
        Assert.Equal("lost.not_on_loan", repeated.Error?.Definition.Code);
        Assert.Empty(Writes(host, before));

        // Decision 5: "Found" (brief 031) removes the unpaid lost charge.
        var found = await host.Resolve<MarkCopyFoundUseCase>()
            .ExecuteAsync(new MarkCopyFoundRequest(titleId, Id(itemId)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(found.IsSuccess, found.Error?.Definition.Code);
        debits = await DebitsAsync(client, patron);
        lost = Assert.Single(debits, debit => debit.GetProperty("account_line_id").GetInt32() == lost.GetProperty("account_line_id").GetInt32());
        Assert.Equal(0m, lost.GetProperty("amount_outstanding").GetDecimal());
        Assert.Equal(0, (await ItemAsync(client, itemId)).GetProperty("lost_status").GetInt32());
    }

    [Fact]
    public async Task Rule_039_5_a_repeat_after_write_a_alone_returns_and_marks_lost_without_a_second_charge()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var titles = new TestKohaTitles(client);
        await using var returns = new TestKohaReturns(client);
        var titleId = await titles.CreateRecordAsync("""[{"245":{"ind1":"0","ind2":"0","subfields":[{"a":"CHECK039 Repeat title"}]}}]""");
        var itemId = await CreatePricedItemAsync(client, titleId, 5m);
        var patron = await CreatePatronAsync(client, patrons);
        returns.CheckedOut(itemId);
        var checkoutId = await LendAsync(client, patron, itemId);

        // Write A, made with Koha directly, as if the sequence had stopped after it.
        var first = await AddDebitAsync(client, patron, "LOST", 10m, itemId, checkoutId);

        var before = host.Api.Exchanges.Count;
        var marked = await MarkLostAsync(host, patron, itemId);

        Assert.True(marked.IsSuccess, marked.Error?.Definition.Code);
        Assert.Equal(["POST /api/v1/checkins", $"PUT /api/v1/biblios/{titleId}/items/{itemId}"], Writes(host, before));
        var lost = Assert.Single(await DebitsAsync(client, patron), debit => debit.GetProperty("type").GetString() == "LOST");
        Assert.Equal(first, lost.GetProperty("account_line_id").GetInt32());
        Assert.Equal(1, (await ItemAsync(client, itemId)).GetProperty("lost_status").GetInt32());
    }

    [Fact]
    public async Task Rules_039_3_and_4_a_copy_without_a_price_and_a_title_with_a_waiting_reservation_are_refused_with_no_write()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        await using var titles = new TestKohaTitles(client);
        await using var returns = new TestKohaReturns(client);
        await using var holds = new TestKohaHolds(client);
        var borrower = await CreatePatronAsync(client, patrons);
        var reader = await CreatePatronAsync(client, patrons);

        var unpricedTitle = await titles.CreateRecordAsync("""[{"245":{"ind1":"0","ind2":"0","subfields":[{"a":"CHECK039 Unpriced title"}]}}]""");
        var unpriced = await titles.CreateItemAsync(unpricedTitle, "TEST");
        returns.CheckedOut(unpriced);
        await LendAsync(client, borrower, unpriced);

        var reservedTitle = await titles.CreateRecordAsync("""[{"245":{"ind1":"0","ind2":"0","subfields":[{"a":"CHECK039 Reserved title"}]}}]""");
        var reserved = await CreatePricedItemAsync(client, reservedTitle, 8m);
        returns.CheckedOut(reserved);
        await LendAsync(client, borrower, reserved);
        await holds.PlaceAsync(reader, int.Parse(reservedTitle, CultureInfo.InvariantCulture));

        var before = host.Api.Exchanges.Count;
        Assert.Equal("lost.no_price", (await MarkLostAsync(host, borrower, unpriced)).Error?.Definition.Code);
        Assert.Equal("lost.reserved", (await MarkLostAsync(host, borrower, reserved)).Error?.Definition.Code);

        Assert.Empty(Writes(host, before));
        Assert.Equal(2, (await CheckoutsAsync(client, borrower)).GetArrayLength());
        Assert.DoesNotContain(await DebitsAsync(client, borrower), debit => debit.GetProperty("type").GetString() == "LOST");
        Assert.Equal(0, (await ItemAsync(client, reserved)).GetProperty("lost_status").GetInt32());
    }

    private static Task<ApplicationResult<LoanMarkedLostResponse>> MarkLostAsync(TestKohaHost host, int patron, int itemId) =>
        host.Resolve<MarkLoanLostUseCase>()
            .ExecuteAsync(new MarkLoanLostRequest(Id(patron), Id(itemId)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    /// <summary>Every request after the first <paramref name="before"/> that was not a read, as its method and path.</summary>
    private static List<string> Writes(TestKohaHost host, int before) =>
        [.. host.Api.Exchanges.Skip(before).Where(exchange => exchange.Method != HttpMethod.Get).Select(exchange => $"{exchange.Method} {exchange.Uri.AbsolutePath}")];

    private static async Task<JsonElement> CheckoutsAsync(HttpClient client, int patron) =>
        await GetAsync(client, $"patrons/{patron}/checkouts?_per_page=-1");

    private static async Task<JsonElement> ItemAsync(HttpClient client, int itemId) =>
        await GetAsync(client, $"items/{itemId}");

    private static async Task<List<JsonElement>> DebitsAsync(HttpClient client, int patron) =>
        [.. (await GetAsync(client, $"patrons/{patron}/account/debits?_per_page=-1")).EnumerateArray()];

    private static async Task<JsonElement> GetAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path, Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).Clone();
    }

    /// <summary>Creates an item of the title with a replacement price, without the application, and returns its number.</summary>
    private static async Task<int> CreatePricedItemAsync(HttpClient client, string titleId, decimal price)
    {
        using var response = await client.PostAsJsonAsync(
            $"biblios/{titleId}/items",
            new
            {
                external_id = TestKohaTitles.UniqueBarcode(),
                home_library_id = TestKohaHost.LibraryId,
                holding_library_id = TestKohaHost.LibraryId,
                item_type_id = "TEST",
                replacement_price = price,
            },
            Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("item_id").GetInt32();
    }

    /// <summary>Lends the item with <c>addCheckout</c> of the official contract, and returns the loan's number.</summary>
    private static async Task<int> LendAsync(HttpClient client, int patron, int itemId)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "checkouts")
        {
            Content = JsonContent.Create(new { item_id = itemId, patron_id = patron, library_id = TestKohaHost.LibraryId }),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var response = await client.SendAsync(request, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("checkout_id").GetInt32();
    }

    /// <summary>Adds a debit of the loan without the application, and returns its number.</summary>
    private static async Task<int> AddDebitAsync(HttpClient client, int patron, string type, decimal amount, int itemId, int checkoutId)
    {
        using var response = await client.PostAsJsonAsync(
            $"patrons/{patron}/account/debits",
            new
            {
                type,
                amount,
                library_id = TestKohaHost.LibraryId,
                item_id = itemId,
                checkout_id = checkoutId
            },
            Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("account_line_id").GetInt32();
    }

    private static async Task<int> CreatePatronAsync(HttpClient client, TestKohaPatrons patrons)
    {
        var body = new
        {
            firstname = "Lost",
            surname = $"CHECK039{TestKohaPatrons.Unique()}",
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

    private static string Id(int value) => value.ToString(CultureInfo.InvariantCulture);
}
