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
/// count, a renewal by barcode, rule 5 for a returned loan, rule 6 for Koha's <c>too_many</c>, and rule 10. They run the
/// use cases of Application with the Koha integration, as Api does. Each check creates its own patron of the patron type
/// <c>FREE</c> and its own items, returns what it checked out, and deletes them all. They skip themselves when the five
/// MINIOASIS_TEST_KOHA_* variables are absent.
/// </summary>
/// <remarks>
/// The limit of rule 6 is the test Koha's own effective rule for <c>FREE</c>, read by rule 10, so the check holds for
/// any limit the maintainer sets there, up to <see cref="MostRenewals"/>.
/// </remarks>
[Trait("Category", "TestKoha")]
public sealed class RenewalTestKohaChecks
{
    /// <summary>The patron type with no enrolment fee that the test Koha keeps for the checks (<c>koha-config.md</c>, section 2).</summary>
    private const string PatronType = "FREE";

    /// <summary>The most renewals that the check makes to reach the limit, so that a large limit cannot make it slow.</summary>
    private const int MostRenewals = 20;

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
        var patron = await CreatePatronAsync(client, patrons);
        await CheckOutAsync(client, patron, record.ItemId);

        // Rule 10: the limit is the value of Koha's effective rule for the patron's category.
        var listed = await ListAsync(host, patron);
        var effective = await EffectiveRenewalsAllowedAsync(client);
        Assert.Equal(int.Parse(effective, NumberStyles.None, CultureInfo.InvariantCulture), listed.RenewalsAllowed);
        var limit = listed.RenewalsAllowed!.Value;
        Assert.InRange(limit, 1, MostRenewals);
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
        for (var count = 2; count <= limit; count++)
        {
            var again = await RenewAsync(host, patron, record.ItemId.ToString(CultureInfo.InvariantCulture));
            Assert.True(again.IsSuccess, $"Expected renewal {count} of {limit}, got {again.Error?.Definition.Code}.");
            Assert.Equal(count, again.Value.Renewals);
        }

        AssertError(await RenewAsync(host, patron, record.ItemId.ToString(CultureInfo.InvariantCulture)), RenewalErrorDefinitions.LimitReached);
        Assert.Equal(limit, Assert.Single(await RawCheckoutsAsync(client, patron)).GetProperty("renewals_count").GetInt32());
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
        var patron = await CreatePatronAsync(client, patrons);
        await CheckOutAsync(client, patron, record.ItemId);
        var checkoutId = Assert.Single(await RawCheckoutsAsync(client, patron)).GetProperty("checkout_id").GetInt32();

        // Rule 3: the barcode in lower case and with white space around it finds the item, and its loan is renewed.
        var renewed = await host.Resolve<IRenewLoanByBarcodeUseCase>()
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

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static void AssertError<TResponse>(ApplicationResult<TResponse> result, ApplicationErrorDefinition expected)
        where TResponse : class =>
        Assert.True(
            !result.IsSuccess && ReferenceEquals(expected, result.Error.Definition),
            $"Expected {expected.Code}, got {(result.IsSuccess ? "success" : result.Error.Definition.Code)}.");

    private static Task<ApplicationResult<LoanResponse>> RenewAsync(TestKohaHost host, int patronId, string itemId) =>
        host.Resolve<IRenewLoanUseCase>()
            .ExecuteAsync(new RenewLoanRequest(patronId.ToString(CultureInfo.InvariantCulture), itemId), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    private static async Task<PatronLoansResponse> ListAsync(TestKohaHost host, int patronId)
    {
        var result = await host.Resolve<IListPatronLoansUseCase>()
            .ExecuteAsync(new ListPatronLoansRequest(patronId.ToString(CultureInfo.InvariantCulture)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected the loans, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    /// <summary>Koha's effective rule <c>renewalsallowed</c> for <see cref="PatronType"/>, read without the application.</summary>
    private static async Task<string> EffectiveRenewalsAllowedAsync(HttpClient client)
    {
        using var response = await client.GetAsync($"circulation_rules?patron_category_id={PatronType}&rules=renewalsallowed", Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var entry = Assert.Single((await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).EnumerateArray());
        Assert.Equal("*", entry.GetProperty("context").GetProperty("patron_category_id").GetString());
        return entry.GetProperty("renewalsallowed").GetString()!;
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
}
