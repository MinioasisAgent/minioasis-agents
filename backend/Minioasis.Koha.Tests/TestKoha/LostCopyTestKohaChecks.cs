using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Shared.Requests;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The checks of brief 031, part 3, against the test Koha (TS-013). They run the use cases of Application with the Koha
/// integration, as Api does. Each creates a title with a copy, and the check of a lent copy also a patron of the type
/// <c>3BOOKS</c> and a loan; each removes all of them. They need the item type <c>TEST</c> and the patron type
/// <c>3BOOKS</c>, and skip themselves when the five MINIOASIS_TEST_KOHA_* variables are absent. Rules 5 and 6 are proven
/// by unit tests, because the test Koha cannot make a loan late without waiting; these checks show that the
/// answers they read have the shapes that those unit tests use.
/// </summary>
[Trait("Category", "TestKoha")]
public sealed class LostCopyTestKohaChecks
{
    /// <summary>The one item type of the test Koha (<c>koha-config.md</c>).</summary>
    private const string MaterialType = "TEST";

    /// <summary>A patron type that the test Koha holds; it charges an enrolment fee, which the check pays before the loan.</summary>
    private const string PatronType = "3BOOKS";

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    [Fact]
    public async Task Rules_031_2_and_3_a_copy_is_marked_lost_and_found_and_a_repeat_writes_nothing()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        var (titleId, copyId) = await AddTitleWithCopyAsync(host, titles, price: null);

        AssertSuccess(await LostAsync(host, titleId, copyId));
        Assert.Equal(["lost"], (await CopyAsync(host, titleId)).Status);
        Assert.Equal(1, await LostStatusAsync(titles, titleId, copyId));

        var writes = Writes(host);
        AssertSuccess(await LostAsync(host, titleId, copyId));
        Assert.Equal(writes, Writes(host));
        Assert.Equal(1, await LostStatusAsync(titles, titleId, copyId));

        AssertSuccess(await FoundAsync(host, titleId, copyId));
        Assert.Equal(["available"], (await CopyAsync(host, titleId)).Status);
        Assert.Equal(0, await LostStatusAsync(titles, titleId, copyId));

        writes = Writes(host);
        AssertSuccess(await FoundAsync(host, titleId, copyId));
        Assert.Equal(writes, Writes(host));

        // Rule 4: a copy that the title does not have is not found by the read, and nothing is written.
        writes = Writes(host);
        var missing = await LostAsync(host, titleId, "2147483647");
        Assert.Equal("titles.copy_not_found", missing.Error?.Definition.Code);
        Assert.Equal(writes, Writes(host));
    }

    [Fact]
    public async Task Rules_031_2_and_3_a_lent_copy_is_refused_by_both_and_its_lost_status_stays_0()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        await using var patrons = new TestKohaPatrons(client);
        await using var returns = new TestKohaReturns(client);
        var (titleId, copyId) = await AddTitleWithCopyAsync(host, titles, price: 45.90m);
        returns.CheckedOut(int.Parse(copyId, CultureInfo.InvariantCulture));
        var patron = await CreatePatronAsync(client, patrons);
        await LendAsync(client, patron, copyId);

        var writes = Writes(host);
        var lost = await LostAsync(host, titleId, copyId);
        var found = await FoundAsync(host, titleId, copyId);

        Assert.Equal(("titles.copy_on_loan", "titles.copy_on_loan"), (lost.Error?.Definition.Code, found.Error?.Definition.Code));
        Assert.Equal(writes, Writes(host));
        Assert.Equal(0, await LostStatusAsync(titles, titleId, copyId));

        // The item read with its checkout and the loans read with the item's price have the shapes that the unit tests
        // of rules 5 and 6 use. The loan is not late, so the copy does not count as lost and no patron is read.
        var copy = await CopyAsync(host, titleId);
        Assert.Equal(["checked_out"], copy.Status);
        Assert.Equal(45.9m, copy.Price);
        Assert.DoesNotContain(host.Api.Exchanges, exchange => exchange.Uri.AbsolutePath.EndsWith($"/patrons/{patron}", StringComparison.Ordinal));
        var loans = await host.Resolve<IListPatronLoansUseCase>()
            .ExecuteAsync(new ListPatronLoansRequest(patron.ToString(CultureInfo.InvariantCulture)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(loans.IsSuccess, $"Expected the loans, got {loans.Error?.Definition.Code}.");
        Assert.False(Assert.Single(loans.Value.Loans).Lost);
    }

    [Fact]
    public async Task Rule_031_1_a_copy_added_with_a_price_has_it_and_a_save_without_a_price_clears_it()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);

        var titleId = await AddTitleAsync(host, titles);
        var barcode = TestKohaTitles.UniqueBarcode();
        var added = await host.Resolve<IAddCopyUseCase>()
            .ExecuteAsync(new AddCopyRequest(titleId) { Barcode = SubmittedField.Of(barcode), Price = SubmittedNumber.Of(45.90m) }, Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(added.IsSuccess, $"Expected a copy, got {added.Error?.Definition.Code}.");
        Assert.Equal(45.9m, added.Value.Price);
        Assert.Equal(45.9m, (await CopyAsync(host, titleId)).Price);

        var saved = await host.Resolve<IUpdateCopyUseCase>()
            .ExecuteAsync(new UpdateCopyRequest(added.Value.Id, new AddCopyRequest(titleId) { Barcode = SubmittedField.Of(barcode) }), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(saved.IsSuccess, $"Expected the copy saved, got {saved.Error?.Definition.Code}.");
        Assert.Null((await CopyAsync(host, titleId)).Price);
        var item = Assert.Single(await titles.ItemsAsync(titleId));
        Assert.Equal(JsonValueKind.Null, item.GetProperty("replacement_price").ValueKind);
    }

    [Fact]
    public async Task Rule_031_6_the_fine_rules_are_read_with_the_limit_at_the_copys_price_as_koha_holds_it()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();

        var rules = await host.Resolve<IFineEstimateGateway>().ReadFineRulesAsync(PatronType, Cancellation).WaitAsync(CheckLimit, Cancellation);

        Assert.True(rules.IsRead, rules.Outcome.ToString());
        using var response = await client.GetAsync(
            $"circulation_rules?effective=true&patron_category_id={PatronType}&library_id=*&item_type_id=*&rules=cap_fine_to_replacement_price",
            Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var held = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation))[0];
        var value = held.TryGetProperty("cap_fine_to_replacement_price", out var element) && element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : null;
        Assert.Equal(value is not (null or "" or "0"), rules.Value.CapToPrice);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>The number of requests other than GET that the application sent to Koha so far.</summary>
    private static int Writes(TestKohaHost host) => host.Api.Exchanges.Count(exchange => exchange.Method != HttpMethod.Get);

    private static void AssertSuccess(Application.Shared.Results.ApplicationResult<CopyChangedResponse> result) =>
        Assert.True(result.IsSuccess, $"Expected success, got {result.Error?.Definition.Code}.");

    private static async Task<string> AddTitleAsync(TestKohaHost host, TestKohaTitles titles)
    {
        var added = await host.Resolve<IAddTitleUseCase>()
            .ExecuteAsync(
                new AddTitleRequest
                {
                    Title = SubmittedField.Of($"Minioasis test Koha check of brief 031, {TestKohaTitles.UniqueBarcode()}"),
                    MaterialTypeId = SubmittedField.Of(MaterialType),
                    NoIsbn = true,
                },
                Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(added.IsSuccess, $"Expected a title, got {added.Error?.Definition.Code}.");
        titles.Created(added.Value.Id);
        return added.Value.Id;
    }

    private static async Task<(string TitleId, string CopyId)> AddTitleWithCopyAsync(TestKohaHost host, TestKohaTitles titles, decimal? price)
    {
        var titleId = await AddTitleAsync(host, titles);
        var copy = await host.Resolve<IAddCopyUseCase>()
            .ExecuteAsync(
                new AddCopyRequest(titleId)
                {
                    Barcode = SubmittedField.Of(TestKohaTitles.UniqueBarcode()),
                    Price = price is { } value ? SubmittedNumber.Of(value) : SubmittedNumber.Absent,
                },
                Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(copy.IsSuccess, $"Expected a copy, got {copy.Error?.Definition.Code}.");
        return (titleId, copy.Value.Id);
    }

    private static Task<Application.Shared.Results.ApplicationResult<CopyChangedResponse>> LostAsync(TestKohaHost host, string titleId, string copyId) =>
        host.Resolve<IMarkCopyLostUseCase>().ExecuteAsync(new MarkCopyLostRequest(titleId, copyId), Cancellation).WaitAsync(CheckLimit, Cancellation);

    private static Task<Application.Shared.Results.ApplicationResult<CopyChangedResponse>> FoundAsync(TestKohaHost host, string titleId, string copyId) =>
        host.Resolve<IMarkCopyFoundUseCase>().ExecuteAsync(new MarkCopyFoundRequest(titleId, copyId), Cancellation).WaitAsync(CheckLimit, Cancellation);

    /// <summary>The title's one copy, as <c>getTitle</c> returns it.</summary>
    private static async Task<CopyResponse> CopyAsync(TestKohaHost host, string titleId)
    {
        var result = await host.Resolve<IGetTitleUseCase>()
            .ExecuteAsync(new GetTitleRequest(titleId), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected the title, got {result.Error?.Definition.Code}.");
        return Assert.Single(result.Value.Copies);
    }

    /// <summary>Koha's own <c>lost_status</c> of the item, read without the application.</summary>
    private static async Task<int> LostStatusAsync(TestKohaTitles titles, string titleId, string copyId)
    {
        var item = (await titles.ItemsAsync(titleId)).Single(item => item.GetProperty("item_id").GetInt32().ToString(CultureInfo.InvariantCulture) == copyId);
        return item.GetProperty("lost_status").GetInt32();
    }

    /// <summary>
    /// Creates a patron of <see cref="PatronType"/> with <c>addPatron</c>, records it for the clean-up, and pays the
    /// enrolment fee, which otherwise blocks a loan (test Koha, 26.11, 2026-12-13).
    /// </summary>
    private static async Task<int> CreatePatronAsync(HttpClient client, TestKohaPatrons patrons)
    {
        var body = new
        {
            firstname = "Lost",
            surname = $"CHECK031{TestKohaPatrons.Unique()}",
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

        var owed = await patrons.BalanceAsync(patronId);
        if (owed > 0)
        {
            using var payment = await client.PostAsJsonAsync(
                $"patrons/{patronId}/account/credits",
                new
                {
                    amount = owed,
                    credit_type = "PAYMENT",
                    library_id = TestKohaHost.LibraryId
                },
                Cancellation);
            Assert.Equal(HttpStatusCode.Created, payment.StatusCode);
        }

        return patronId;
    }

    /// <summary>Lends the copy to the patron with <c>addCheckout</c> of the official contract, without the application.</summary>
    private static async Task LendAsync(HttpClient client, int patronId, string copyId)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "checkouts")
        {
            Content = JsonContent.Create(new
            {
                item_id = int.Parse(copyId, CultureInfo.InvariantCulture),
                patron_id = patronId,
                library_id = TestKohaHost.LibraryId,
            }),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        using var response = await client.SendAsync(request, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }
}
