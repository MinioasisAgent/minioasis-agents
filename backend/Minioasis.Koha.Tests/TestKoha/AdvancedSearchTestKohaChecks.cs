using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Requests;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The checks of brief 025, part 3, against the test Koha (TS-013). They run the use cases of Application with the Koha
/// integration, as Api does, search with values unique to the run, so that records of other sessions cannot change the
/// result, and delete what they create. They need the patron type <c>FREE</c> and the item type <c>TEST</c>
/// (<c>koha-config.md</c>, sections 2 and 7), and skip themselves when the five MINIOASIS_TEST_KOHA_* variables are
/// absent.
/// </summary>
[Trait("Category", "TestKoha")]
public sealed class AdvancedSearchTestKohaChecks
{
    private const string PatronType = "FREE";
    private const string MaterialType = "TEST";

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    /// <summary>
    /// Rules 1 to 3: Address 1 by two words in another letter case and Date enrolled from and to find the one patron
    /// that meets both; a patron with the same address enrolled earlier is left out. The IC matches two words that are
    /// both contained in the one IC, and not a word that is not.
    /// </summary>
    [Fact]
    public async Task Rules_025_1_to_3_find_a_patron_by_address_1_and_date_enrolled_and_by_words_of_the_ic()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var unique = TestKohaPatrons.Unique();
        var address = $"12 Jalan ADV{unique} Ampang";

        var enrolled = await CreatePatronAsync(client, patrons, unique, "Ann", address, "2026-12-05", $"MA{unique}X9");
        await CreatePatronAsync(client, patrons, unique, "Ben", address, "2025-01-10", ic: null);

        var both = await SearchPatronsAsync(host, new PatronAdvancedSearchRequest { AddressLine1 = $"ampang adv{unique.ToLowerInvariant()}" });
        Assert.Equal(2, both.Total);

        var found = await SearchPatronsAsync(host, new PatronAdvancedSearchRequest
        {
            AddressLine1 = $"adv{unique.ToLowerInvariant()}",
            DateEnrolledFrom = "2026-12-05",
            DateEnrolledTo = "2026-12-31",
        });
        Assert.Equal(1, found.Total);
        Assert.Equal(Id(enrolled), Assert.Single(found.Patrons).Id);

        var byIc = await SearchPatronsAsync(host, new PatronAdvancedSearchRequest { Ic = $"x9 ma{unique[..6]} {unique[6..].ToLowerInvariant()}" });
        Assert.Equal(Id(enrolled), Assert.Single(byIc.Patrons).Id);
        Assert.Empty((await SearchPatronsAsync(host, new PatronAdvancedSearchRequest { Ic = $"MA{unique} ZZ" })).Patrons);
    }

    /// <summary>
    /// Rules 5 and 6: a title found by the barcode of one of its three copies comes back with all three; a title found
    /// by Copy status "Checked out" while one copy is lent, and not found by it after the return. A second title of the
    /// run that has no lent copy is never found by that status.
    /// </summary>
    [Fact]
    public async Task Rules_025_5_and_6_find_a_title_by_a_copy_barcode_with_all_its_copies_and_by_checked_out()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        await using var patrons = new TestKohaPatrons(client);
        await using var returns = new TestKohaReturns(client);
        var unique = "ADV" + TestKohaTitles.UniqueBarcode();

        var lentTitle = await AddTitleAsync(host, titles, $"Minioasis check of brief 025, {unique}, lent");
        var otherTitle = await AddTitleAsync(host, titles, $"Minioasis check of brief 025, {unique}, shelved");
        var barcodes = new List<string>();
        var copyIds = new List<int>();
        foreach (var _ in Enumerable.Range(0, 3))
        {
            var (barcode, copyId) = await AddCopyAsync(host, lentTitle);
            barcodes.Add(barcode);
            copyIds.Add(copyId);
        }

        await AddCopyAsync(host, otherTitle);

        // Rule 5: one copy's barcode, in another letter case, finds the title with its three copies.
        var byBarcode = await SearchTitlesAsync(host, new TitleAdvancedSearchRequest { CopyBarcode = barcodes[1].ToLowerInvariant() });
        var entry = Assert.Single(byBarcode.Titles);
        Assert.Equal((lentTitle, 3), (entry.Id, entry.CopyCount));
        Assert.False(byBarcode.HasMore);

        var notLent = new TitleAdvancedSearchRequest { Title = unique, CopyStatus = "checked_out" };
        Assert.Empty((await SearchTitlesAsync(host, notLent)).Titles);

        var patron = await TitleTestKohaChecks.CreatePatronAsync(client, patrons);
        returns.CheckedOut(copyIds[2]);
        var loan = await host.Resolve<ICheckOutBookUseCase>()
            .ExecuteAsync(new CheckOutBookRequest(patron.ToString(CultureInfo.InvariantCulture), barcodes[2]), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(loan.IsSuccess, $"Expected a loan, got {loan.Error?.Definition.Code}.");

        // Rule 6 while the copy is lent: the lent title only, with all of its copies and the checkout.
        var lent = Assert.Single((await SearchTitlesAsync(host, notLent)).Titles);
        Assert.Equal((lentTitle, 3, 1), (lent.Id, lent.CopyCount, lent.CheckoutCount));

        await returns.ReturnAsync(copyIds[2]);
        Assert.Empty((await SearchTitlesAsync(host, notLent)).Titles);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static string Id(int patronId) => patronId.ToString(CultureInfo.InvariantCulture);

    private static async Task<PatronSearchResponse> SearchPatronsAsync(TestKohaHost host, PatronAdvancedSearchRequest advanced)
    {
        var result = await host.Resolve<ISearchPatronsUseCase>()
            .ExecuteAsync(new SearchPatronsRequest("", 1, 50, advanced), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected patrons, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    private static async Task<TitleSearchResponse> SearchTitlesAsync(TestKohaHost host, TitleAdvancedSearchRequest advanced)
    {
        var result = await host.Resolve<ISearchTitlesUseCase>()
            .ExecuteAsync(new SearchTitlesRequest("", 1, 20, advanced), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected titles, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    private static async Task<string> AddTitleAsync(TestKohaHost host, TestKohaTitles titles, string title)
    {
        var added = await host.Resolve<IAddTitleUseCase>()
            .ExecuteAsync(
                new AddTitleRequest { Title = SubmittedField.Of(title), MaterialTypeId = SubmittedField.Of(MaterialType) },
                Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(added.IsSuccess, $"Expected a title, got {added.Error?.Definition.Code}.");
        titles.Created(added.Value.Id);
        return added.Value.Id;
    }

    private static async Task<(string Barcode, int CopyId)> AddCopyAsync(TestKohaHost host, string titleId)
    {
        var barcode = TestKohaTitles.UniqueBarcode();
        var copy = await host.Resolve<IAddCopyUseCase>()
            .ExecuteAsync(new AddCopyRequest(titleId) { Barcode = SubmittedField.Of(barcode) }, Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(copy.IsSuccess, $"Expected a copy, got {copy.Error?.Definition.Code}.");
        return (barcode, int.Parse(copy.Value.Id, CultureInfo.InvariantCulture));
    }

    /// <summary>Creates a patron with <c>addPatron</c>, without the application, and records it for the clean-up.</summary>
    private static async Task<int> CreatePatronAsync(
        HttpClient client,
        TestKohaPatrons patrons,
        string unique,
        string firstName,
        string address,
        string dateEnrolled,
        string? ic)
    {
        var body = new Dictionary<string, object>
        {
            ["firstname"] = firstName,
            ["surname"] = $"MOADV{unique}",
            ["address"] = address,
            ["category_id"] = PatronType,
            ["library_id"] = TestKohaHost.LibraryId,
            ["date_enrolled"] = dateEnrolled,
            ["expiry_date"] = "2099-12-31",
        };
        if (ic is not null)
        {
            body["extended_attributes"] = new[] { new { type = "IC", value = ic } };
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "patrons") { Content = JsonContent.Create(body) };
        request.Headers.Add("x-confirm-not-duplicate", "1");
        using var response = await client.SendAsync(request, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var patronId = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("patron_id").GetInt32();
        patrons.Created(patronId);
        return patronId;
    }
}
