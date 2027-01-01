using Minioasis.Application.Loans.Requests;
using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.UseCases;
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
/// The checks of brief 025, part 3, the search checks of brief 032, and the checks of briefs 042 and 047, against the test Koha (TS-013). They run the use cases of Application with the Koha
/// integration, as Api does, search with values unique to the run, so that records of other sessions cannot change the
/// result, and delete what they create. They need the patron type <c>FREE</c> and the item type <c>TEST</c>
/// (<c>koha-config.md</c>), and skip themselves when the five MINIOASIS_TEST_KOHA_* variables are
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
    /// that meets both; a patron with the same address enrolled earlier is left out. The ID matches two words that are
    /// both contained in the one ID, and not a word that is not. Brief 054, rule 4: the ID matches the attribute
    /// <c>IDNUMBER</c> only, so the value of the earlier patron's old attribute <c>IC</c> finds nothing.
    /// </summary>
    [Fact]
    public async Task Rules_025_1_to_3_and_054_4_find_a_patron_by_address_1_and_date_enrolled_and_by_words_of_the_id_and_not_by_an_old_ic()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var unique = TestKohaPatrons.Unique();
        var address = $"12 Jalan ADV{unique} Ampang";

        var enrolled = await CreatePatronAsync(client, patrons, unique, "Ann", address, "2026-12-05", $"MA{unique}X9");
        await CreatePatronAsync(client, patrons, unique, "Ben", address, "2025-01-10", idNumber: null, oldIc: $"MB{unique}");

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

        var byIdNumber = await SearchPatronsAsync(host, new PatronAdvancedSearchRequest { IdNumber = $"x9 ma{unique[..6]} {unique[6..].ToLowerInvariant()}" });
        Assert.Equal(Id(enrolled), Assert.Single(byIdNumber.Patrons).Id);
        Assert.Empty((await SearchPatronsAsync(host, new PatronAdvancedSearchRequest { IdNumber = $"MA{unique} ZZ" })).Patrons);
        Assert.Empty((await SearchPatronsAsync(host, new PatronAdvancedSearchRequest { IdNumber = $"MB{unique}" })).Patrons);
    }

    /// <summary>
    /// Brief 042, rules 1 and 2: of two patrons with the last name of the run, the first is terminated with the use case
    /// of brief 030. The last name with Terminated finds only the first, and without it finds both. Terminated beside the
    /// ID, which is also an extended attribute, still finds the first (decision 3).
    /// </summary>
    [Fact]
    public async Task Brief_042_rules_1_and_2_terminated_finds_only_the_terminated_patron()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var unique = TestKohaPatrons.Unique();
        var lastName = $"MOADV{unique}";
        var address = $"1 Jalan TRM{unique}";

        var terminated = await CreatePatronAsync(client, patrons, unique, "Ann", address, "2026-12-05", $"MT{unique}");
        var active = await CreatePatronAsync(client, patrons, unique, "Ben", address, "2026-12-05", idNumber: null);
        var termination = await host.Resolve<TerminatePatronUseCase>()
            .ExecuteAsync(new TerminatePatronRequest(Id(terminated), "rules_broken", 0m, Held: 0m, Explanation: "Damaged a book"), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(termination.IsSuccess, $"Expected a termination, got {termination.Error?.Definition.Code}.");

        var only = await SearchPatronsAsync(host, new PatronAdvancedSearchRequest { LastName = lastName, Terminated = true });
        Assert.Equal(1, only.Total);
        Assert.Equal(Id(terminated), Assert.Single(only.Patrons).Id);

        var both = await SearchPatronsAsync(host, new PatronAdvancedSearchRequest { LastName = lastName });
        Assert.Equal(2, both.Total);
        Assert.Equal([Id(terminated), Id(active)], both.Patrons.Select(patron => patron.Id));

        var byIdNumber = await SearchPatronsAsync(host, new PatronAdvancedSearchRequest { IdNumber = $"MT{unique}", Terminated = true });
        Assert.Equal(Id(terminated), Assert.Single(byIdNumber.Patrons).Id);
    }

    /// <summary>
    /// Brief 047, part 3: the home page's search, with only the card number, page 1, and page size 1. The card number
    /// with one or two leading zeros finds exactly the one patron, with <c>total</c> 1; a part of the card number, or the
    /// card number with a digit added, does not find that patron (digits compared whole); a card number that nobody
    /// holds gives <c>total</c> 0. A patron of a category of the type "Staff", the service account included, is never
    /// found by the card number (brief 006, rule 3).
    /// </summary>
    [Fact]
    public async Task Brief_047_part_3_a_card_number_alone_finds_exactly_its_patron_and_never_a_staff_patron()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var unique = TestKohaPatrons.Unique();
        var address = $"3 Jalan CRD{unique}";
        var categories = await ListAsync(client, "patron_categories?_per_page=-1");
        var staffCodes = categories.Where(category => category.GetProperty("category_type").GetString() == "S")
            .Select(category => category.GetProperty("patron_category_id").GetString()!).ToList();
        Assert.True(staffCodes.Count > 0, "The test Koha holds no patron category of the type Staff.");

        var patron = await CreatePatronAsync(client, patrons, unique, "Ann", address, "2026-12-05", idNumber: null);
        var staff = await CreatePatronAsync(client, patrons, unique, "Ben", address, "2026-12-05", idNumber: null, staffCodes[0]);
        var card = (await patrons.GetAsync(patron)).GetProperty("cardnumber").GetString()!;
        var staffCard = (await patrons.GetAsync(staff)).GetProperty("cardnumber").GetString()!;
        Assert.True(
            card.Length > 1 && card.All(char.IsAsciiDigit) && card[0] != '0' && staffCard.All(char.IsAsciiDigit),
            "The test Koha gave a card number that is not digits; autoMemberNum is expected on.");

        foreach (var typed in new[] { card, "0" + card, "00" + card })
        {
            var found = await SearchPatronsAsync(host, new PatronAdvancedSearchRequest { CardNumber = typed }, pageSize: 1);
            Assert.Equal(1, found.Total);
            var only = Assert.Single(found.Patrons);
            Assert.Equal((Id(patron), card), (only.Id, only.CardNumber));
        }

        // Digits compared whole: neither a part of the card number nor the card number with a digit added finds it.
        foreach (var typed in new[] { card[..^1], card[1..], card + "0" })
        {
            var other = await SearchPatronsAsync(host, new PatronAdvancedSearchRequest { CardNumber = typed }, pageSize: 1);
            Assert.True(other.Total <= 1, $"Koha found {other.Total} patrons for one card number.");
            Assert.DoesNotContain(Id(patron), other.Patrons.Select(found => found.Id));
        }

        // A card number that nobody holds, as Koha's own list confirms first.
        var nobody = "9" + DateTime.UtcNow.ToString("yyMMddHHmmssfff", CultureInfo.InvariantCulture);
        Assert.Empty(await ListAsync(client, $"patrons?cardnumber={nobody}&_match=exact"));
        var none = await SearchPatronsAsync(host, new PatronAdvancedSearchRequest { CardNumber = nobody }, pageSize: 1);
        Assert.Equal(0, none.Total);
        Assert.Empty(none.Patrons);

        // Brief 006, rule 3: the staff patron of this check, and every patron of a Staff category with a card number
        // of digits, the service account included, gives total 0.
        var staffCards = new List<string> { "00" + staffCard };
        foreach (var code in staffCodes)
        {
            foreach (var member in await ListAsync(client, $"patrons?category_id={Uri.EscapeDataString(code)}&_match=exact&_per_page=-1"))
            {
                if (member.TryGetProperty("cardnumber", out var value) && value.GetString() is { Length: > 0 } text && text.All(char.IsAsciiDigit))
                {
                    staffCards.Add(text);
                }
            }
        }

        Assert.Contains(staffCard, staffCards);
        foreach (var typed in staffCards)
        {
            var hidden = await SearchPatronsAsync(host, new PatronAdvancedSearchRequest { CardNumber = typed }, pageSize: 1);
            Assert.Equal(0, hidden.Total);
        }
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
        var loan = await host.Resolve<CheckOutBookUseCase>()
            .ExecuteAsync(new CheckOutBookRequest(patron.ToString(CultureInfo.InvariantCulture), barcodes[2]), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(loan.IsSuccess, $"Expected a loan, got {loan.Error?.Definition.Code}.");

        // Rule 6 while the copy is lent: the lent title only, with all of its copies and the checkout.
        var lent = Assert.Single((await SearchTitlesAsync(host, notLent)).Titles);
        Assert.Equal((lentTitle, 3, 1), (lent.Id, lent.CopyCount, lent.CheckoutCount));

        await returns.ReturnAsync(copyIds[2]);
        Assert.Empty((await SearchTitlesAsync(host, notLent)).Titles);
    }

    /// <summary>
    /// Brief 032, rule 6: Publisher, Series, and Copy source each find the title whose record or copy holds the number of
    /// an entry whose name contains the words, and not a title that holds another entry of the run.
    /// </summary>
    [Fact]
    public async Task Brief_032_finds_a_title_by_the_name_of_its_publisher_its_series_and_the_source_of_a_copy()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        await using var vendors = new TestKohaVendors(client);
        var unique = "ADV" + TestKohaTitles.UniqueBarcode();
        var publisherId = await vendors.CreateAsync($"MOV {unique} Alpha Press", "Publisher");
        var otherPublisherId = await vendors.CreateAsync($"MOV {unique} Beta Press", "Publisher");
        var seriesId = await vendors.CreateAsync($"MOV {unique} 現代詩叢", "Series");
        var sourceId = await vendors.CreateAsync($"MOV {unique} 誠品書店", "Source");
        var found = await AddTitleAsync(host, titles, $"Minioasis check of brief 032, {unique}, found", publisherId, seriesId);
        await AddTitleAsync(host, titles, $"Minioasis check of brief 032, {unique}, other", otherPublisherId);
        await AddCopyAsync(host, found, sourceId);

        var byPublisher = await SearchTitlesAsync(host, new TitleAdvancedSearchRequest { Publisher = $"alpha {unique.ToLowerInvariant()}" });
        Assert.Equal(found, Assert.Single(byPublisher.Titles).Id);
        var bySeries = await SearchTitlesAsync(host, new TitleAdvancedSearchRequest { Series = $"{unique} 現代詩叢" });
        Assert.Equal(found, Assert.Single(bySeries.Titles).Id);
        var bySource = await SearchTitlesAsync(host, new TitleAdvancedSearchRequest { CopySource = $"誠品書店 {unique}" });
        Assert.Equal(found, Assert.Single(bySource.Titles).Id);
        Assert.Equal(2, (await SearchTitlesAsync(host, new TitleAdvancedSearchRequest { Publisher = unique })).Titles.Count);
    }

    /// <summary>
    /// Brief 032, rule 6 and decision 4: Tag finds, once, the title that holds a tag whose name contains the words, and
    /// not a title that holds only another tag. Koha copies the tags into <c>collection_title</c> only when the
    /// maintainer has mapped <c>690 $a</c> to <c>biblioitems.collectiontitle</c>; until then the check says that this
    /// is not proven.
    /// </summary>
    [Fact]
    public async Task Brief_032_finds_a_title_once_by_the_name_of_one_of_its_tags()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        await using var vendors = new TestKohaVendors(client);
        var unique = "ADV" + TestKohaTitles.UniqueBarcode();
        var searchedId = await vendors.CreateAsync($"MOV {unique} Poetry", "Tag");
        var otherId = await vendors.CreateAsync($"MOV {unique} 拼音", "Tag");
        var found = await AddTitleAsync(host, titles, $"Minioasis check of brief 032, {unique}, tagged", tagIds: [otherId, searchedId]);
        await AddTitleAsync(host, titles, $"Minioasis check of brief 032, {unique}, other tag", tagIds: [otherId]);

        Assert.SkipUnless(
            await titles.CollectionTitleAsync(found) is { Length: > 0 },
            "Not proven: the test Koha does not map 690 $a to biblioitems.collectiontitle (brief 032, decision 4).");

        var byTag = await SearchTitlesAsync(host, new TitleAdvancedSearchRequest { Tag = $"poetry {unique.ToLowerInvariant()}" });
        Assert.Equal(found, Assert.Single(byTag.Titles).Id);
        Assert.Equal(2, (await SearchTitlesAsync(host, new TitleAdvancedSearchRequest { Tag = $"{unique} 拼音" })).Titles.Count);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static string Id(int patronId) => patronId.ToString(CultureInfo.InvariantCulture);

    private static async Task<PatronSearchResponse> SearchPatronsAsync(TestKohaHost host, PatronAdvancedSearchRequest advanced, int pageSize = 50)
    {
        var result = await host.Resolve<SearchPatronsUseCase>()
            .ExecuteAsync(new SearchPatronsRequest("", 1, pageSize, advanced), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected patrons, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    private static async Task<TitleSearchResponse> SearchTitlesAsync(TestKohaHost host, TitleAdvancedSearchRequest advanced)
    {
        var result = await host.Resolve<SearchTitlesUseCase>()
            .ExecuteAsync(new SearchTitlesRequest("", 1, 20, advanced), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected titles, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    private static async Task<string> AddTitleAsync(
        TestKohaHost host,
        TestKohaTitles titles,
        string title,
        string? publisherId = null,
        string? seriesId = null,
        string[]? tagIds = null)
    {
        var added = await host.Resolve<AddTitleUseCase>()
            .ExecuteAsync(
                new AddTitleRequest
                {
                    Title = title,
                    MaterialTypeId = MaterialType,
                    NoIsbn = true,
                    NoAuthor = true,
                    LanguageIds = ["chi"],
                    PublisherId = publisherId is null ? null : publisherId,
                    SeriesId = seriesId is null ? null : seriesId,
                    TagIds = tagIds ?? [],
                },
                Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(added.IsSuccess, $"Expected a title, got {added.Error?.Definition.Code}.");
        titles.Created(added.Value.Id);
        return added.Value.Id;
    }

    private static async Task<(string Barcode, int CopyId)> AddCopyAsync(TestKohaHost host, string titleId, string? sourceId = null)
    {
        var barcode = TestKohaTitles.UniqueBarcode();
        var request = new AddCopyRequest(titleId)
        {
            Barcode = barcode,
            SourceId = sourceId is null ? null : sourceId,
        };
        var copy = await host.Resolve<AddCopyUseCase>()
            .ExecuteAsync(request, Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(copy.IsSuccess, $"Expected a copy, got {copy.Error?.Definition.Code}.");
        return (barcode, int.Parse(copy.Value.Id, CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Creates a patron of <paramref name="category"/>, or of the patron type <c>FREE</c>, with <c>addPatron</c>, without
    /// the application, and records it for the clean-up. The ID is the attribute <c>IDNUMBER</c>, and
    /// <paramref name="oldIc"/> an old attribute <c>IC</c>.
    /// </summary>
    private static async Task<int> CreatePatronAsync(
        HttpClient client,
        TestKohaPatrons patrons,
        string unique,
        string firstName,
        string address,
        string dateEnrolled,
        string? idNumber,
        string category = PatronType,
        string? oldIc = null)
    {
        var body = new Dictionary<string, object>
        {
            ["firstname"] = firstName,
            ["surname"] = $"MOADV{unique}",
            ["address"] = address,
            ["category_id"] = category,
            ["library_id"] = TestKohaHost.LibraryId,
            ["date_enrolled"] = dateEnrolled,
            ["expiry_date"] = "2099-12-31",
        };
        var attributes = new List<object>();
        if (idNumber is not null)
        {
            attributes.Add(new
            {
                type = "IDNUMBER",
                value = idNumber
            });
        }

        if (oldIc is not null)
        {
            attributes.Add(new
            {
                type = "IC",
                value = oldIc
            });
        }

        if (attributes.Count > 0)
        {
            body["extended_attributes"] = attributes;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "patrons") { Content = JsonContent.Create(body) };
        request.Headers.Add("x-confirm-not-duplicate", "1");
        using var response = await client.SendAsync(request, Cancellation);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var patronId = (await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation)).GetProperty("patron_id").GetInt32();
        patrons.Created(patronId);
        return patronId;
    }

    private static async Task<IReadOnlyList<JsonElement>> ListAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path, Cancellation);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        return [.. list.EnumerateArray()];
    }
}
