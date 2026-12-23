using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Shared.Models;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The checks of briefs 006 and 016 against the test Koha (TS-013). They run the use case of Application with the Koha
/// integration, as Api does, create patrons with a unique last name, and delete them. They need a patron type and a
/// category of the type "Staff" in the test Koha (<c>koha-config.md</c> and the service account's own
/// category). They skip themselves when the five MINIOASIS_TEST_KOHA_* variables are absent.
/// </summary>
[Trait("Category", "TestKoha")]
[Collection(WholeListCollection.Name)]
public sealed class PatronSearchTestKohaChecks
{
    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    /// <summary>
    /// Brief 006, rules 2 to 5: one patron found by each of the four ways, a patron without an ID found by name, and no
    /// patron of a category of the type "Staff" returned, the service account included. Brief 054, rules 2 and 4: the
    /// patron without an ID holds an old attribute <c>IC</c>, which gives it no ID and which the search does not match.
    /// </summary>
    [Fact]
    public async Task Rules_006_2_to_5_and_054_2_and_4_find_each_patron_by_each_way_and_never_a_staff_patron_or_an_old_ic()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var categories = await ListAsync(client, "patron_categories?_per_page=-1");
        var patronType = categories.FirstOrDefault(category => category.GetProperty("category_type").GetString() != "S");
        var staffType = categories.FirstOrDefault(category => category.GetProperty("category_type").GetString() == "S");
        Assert.True(patronType.ValueKind == JsonValueKind.Object, "The test Koha holds no patron type.");
        Assert.True(staffType.ValueKind == JsonValueKind.Object, "The test Koha holds no patron category of the type Staff.");
        var patronTypeCode = patronType.GetProperty("patron_category_id").GetString()!;
        var staffTypeCode = staffType.GetProperty("patron_category_id").GetString()!;

        var unique = TestKohaPatrons.Unique();
        var lastName = $"MOFIND{unique}";
        var digits = DateTime.UtcNow.ToString("HHmmssfff", CultureInfo.InvariantCulture);
        var zhiHao = await CreateAsync(client, patrons, new
        {
            firstname = "Zhi Hao",
            surname = lastName,
            other_name = $"王志豪{unique}",
            phone = $"+60 12-{digits}",
            category_id = patronTypeCode,
            expiry_date = "2099-12-31",
            gender = "M",
            date_enrolled = "2026-12-05",
            staff_notes = "Pays in cash",
            extended_attributes = new[] { new { type = "IDNUMBER", value = $"MO{unique}" } },
        });
        var meiLing = await CreateAsync(client, patrons, new
        {
            firstname = "Mei Ling",
            surname = lastName,
            category_id = patronTypeCode,
            expiry_date = "2020-01-01",
            extended_attributes = new[] { new { type = "IC", value = $"MI{unique}" } },
        });
        var staff = await CreateAsync(client, patrons, new
        {
            firstname = "Zhi Hao",
            surname = lastName,
            phone = $"+60 12-{digits}",
            category_id = staffTypeCode,
            expiry_date = "2099-12-31",
        });
        var zhiHaoCard = (await patrons.GetAsync(zhiHao)).GetProperty("cardnumber").GetString()!;
        Assert.True(zhiHaoCard.All(char.IsAsciiDigit), "The test Koha gave a card number that is not digits; autoMemberNum is expected on.");

        // Rule 2.1: the card number with a leading zero.
        Assert.Equal([zhiHao.ToString(CultureInfo.InvariantCulture)], Ids(await SearchAsync(host, "0" + zhiHaoCard)));

        // Rule 2.2: the ID in other letter case, and typed with a hyphen and a space in it.
        Assert.Equal([zhiHao.ToString(CultureInfo.InvariantCulture)], Ids(await SearchAsync(host, $"mo{unique.ToLowerInvariant()}")));
        Assert.Equal([zhiHao.ToString(CultureInfo.InvariantCulture)], Ids(await SearchAsync(host, $"mo-{unique[..6]} {unique[6..].ToLowerInvariant()}")));

        // Rule 2.3: the last digits of the mobile number; the staff patron with the same number is left out (rule 3).
        Assert.Equal([zhiHao.ToString(CultureInfo.InvariantCulture)], Ids(await SearchAsync(host, digits[3..])));

        // Brief 054, rule 4: the value of an old attribute IC finds nothing.
        Assert.Empty(Ids(await SearchAsync(host, $"MI{unique}")));

        // Rule 2.4: words in different names, in other letter case, the Chinese name included; a patron without an ID.
        Assert.Equal([meiLing.ToString(CultureInfo.InvariantCulture)], Ids(await SearchAsync(host, $"mei {lastName.ToLowerInvariant()}")));
        Assert.Equal([zhiHao.ToString(CultureInfo.InvariantCulture)], Ids(await SearchAsync(host, $"志豪{unique} zhi")));

        // A % in the text matches only itself.
        Assert.Empty(Ids(await SearchAsync(host, $"MO%FIND{unique}")));

        // Rules 3 to 5: by the last name, both patrons and not the staff patron, ordered by first name, with the
        // patron type name and Koha's expired value; the total counts beyond the page.
        var both = await SearchAsync(host, lastName);
        Assert.Equal(2, both.Total);
        Assert.Equal([meiLing.ToString(CultureInfo.InvariantCulture), zhiHao.ToString(CultureInfo.InvariantCulture)], Ids(both));
        Assert.Equal([true, false], both.Patrons.Select(patron => patron.Expired));
        Assert.All(both.Patrons, patron => Assert.Equal(NameOrCode(patronType), patron.PatronTypeName));
        Assert.Equal(
            new PatronSummaryResponse(
                zhiHao.ToString(CultureInfo.InvariantCulture), zhiHaoCard, "Zhi Hao", lastName, $"王志豪{unique}", $"MO{unique}",
                $"+60 12-{digits}", NameOrCode(patronType), PatronGender.Male, "2026-12-05", "2099-12-31", Expired: false,
                "Pays in cash"),
            both.Patrons[1]);
        Assert.Null(both.Patrons[0].IdNumber);

        Assert.True(PatronSearch.TryCreate(lastName, out var search));
        var firstOnly = await host.Resolve<ISearchPatronsGateway>()
            .SearchPatronsAsync(search, [staffTypeCode], PatronOrder.ByName, Page(1, 1), TestContext.Current.CancellationToken)
            .WaitAsync(CheckLimit, TestContext.Current.CancellationToken);
        Assert.Equal(2, firstOnly.Total);
        Assert.Equal(meiLing.ToString(CultureInfo.InvariantCulture), Assert.Single(firstOnly.Entries).Id);

        // Rule 3: no patron of a category of the type Staff, the service account included, is found by its card
        // number or its last name.
        var staffCodes = categories.Where(category => category.GetProperty("category_type").GetString() == "S")
            .Select(category => category.GetProperty("patron_category_id").GetString()!);
        foreach (var code in staffCodes)
        {
            foreach (var patron in await ListAsync(client, $"patrons?category_id={Uri.EscapeDataString(code)}&_match=exact&_per_page=-1"))
            {
                var id = patron.GetProperty("patron_id").GetInt32().ToString(CultureInfo.InvariantCulture);
                foreach (var field in new[] { "cardnumber", "surname" })
                {
                    if (patron.TryGetProperty(field, out var value) && value.GetString() is { Length: > 0 } text)
                    {
                        Assert.DoesNotContain(id, Ids(await SearchAsync(host, text)));
                    }
                }
            }
        }

        Assert.DoesNotContain(staff.ToString(CultureInfo.InvariantCulture), Ids(both));
    }

    /// <summary>
    /// Brief 016, rules 1 and 3 to 5, against the test Koha: the pages of a search and of the list of every patron,
    /// with Koha's total, while the Staff categories are left out inside Koha's query and the extended attributes are
    /// embedded. It creates three patrons and one staff patron with a unique last name, and deletes them.
    /// </summary>
    [Fact]
    public async Task Rules_016_1_and_3_to_5_page_a_search_and_the_list_of_every_patron_with_kohas_total()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var patrons = new TestKohaPatrons(client);
        var categories = await ListAsync(client, "patron_categories?_per_page=-1");
        var staffCodes = categories.Where(category => category.GetProperty("category_type").GetString() == "S")
            .Select(category => category.GetProperty("patron_category_id").GetString()!).ToHashSet(StringComparer.Ordinal);
        var patronTypeCode = categories.Select(category => category.GetProperty("patron_category_id").GetString()!)
            .First(code => !staffCodes.Contains(code));
        Assert.NotEmpty(staffCodes);

        var unique = TestKohaPatrons.Unique();
        var lastName = $"MOPAGE{unique}";
        var first = await CreateAsync(client, patrons, new
        {
            firstname = "Ann",
            surname = lastName,
            category_id = patronTypeCode,
            expiry_date = "2099-12-31",
            extended_attributes = new[] { new { type = "IDNUMBER", value = $"MA{unique}" } },
        });
        var second = await CreateAsync(client, patrons, new
        {
            firstname = "Ben",
            surname = lastName,
            category_id = patronTypeCode,
            expiry_date = "2099-12-31",
            extended_attributes = new[] { new { type = "IDNUMBER", value = $"MB{unique}" } },
        });
        var third = await CreateAsync(client, patrons, new
        {
            firstname = "Cai",
            surname = lastName,
            category_id = patronTypeCode,
            expiry_date = "2099-12-31"
        });
        var staff = await CreateAsync(client, patrons, new
        {
            firstname = "Ann",
            surname = lastName,
            category_id = staffCodes.First(),
            expiry_date = "2099-12-31"
        });

        // Rules 3 to 5 with a text: name order across pages, Koha's total without the staff patron, an empty page past the end.
        var pageOne = await SearchAsync(host, lastName, page: 1, pageSize: 2);
        var pageTwo = await SearchAsync(host, lastName, page: 2, pageSize: 2);
        var pastTheEnd = await SearchAsync(host, lastName, page: 3, pageSize: 2);
        Assert.Equal((3, 3, 3), (pageOne.Total, pageTwo.Total, pastTheEnd.Total));
        Assert.Equal([Id(first), Id(second), Id(third)], Ids(pageOne).Concat(Ids(pageTwo)));
        Assert.Empty(pastTheEnd.Patrons);

        // Rules 1, 3, and 4 with an empty text: the newest patrons first, the staff patron, though newest, left out.
        var newest = await SearchAsync(host, "  ", page: 1, pageSize: 2);
        Assert.Equal([Id(third), Id(second)], Ids(newest));

        // Rule 4: Koha's total and the pages count exactly the patrons outside the Staff categories, each once.
        var everyPatron = await ListAsync(client, "patrons?_per_page=-1");
        var visible = everyPatron.Where(patron => !staffCodes.Contains(patron.GetProperty("category_id").GetString()!))
            .Select(patron => patron.GetProperty("patron_id").GetInt32()).OrderDescending()
            .Select(id => id.ToString(CultureInfo.InvariantCulture)).ToList();
        Assert.Equal(visible.Count, newest.Total);
        Assert.True(visible.Count <= 2000, $"The test Koha holds {visible.Count} patrons; this check reads at most 2000.");
        var paged = new List<string>();
        for (var page = 1; (page - 1) * 100 < newest.Total; page++)
        {
            var result = await SearchAsync(host, string.Empty, page, pageSize: 100);
            Assert.Equal(newest.Total, result.Total);
            paged.AddRange(Ids(result));
        }

        Assert.Equal(visible, paged);
        Assert.DoesNotContain(Id(staff), paged);
        Assert.Empty((await SearchAsync(host, string.Empty, page: newest.Total + 1, pageSize: 1)).Patrons);
    }

    private static string Id(int patronId) => patronId.ToString(CultureInfo.InvariantCulture);

    private static string NameOrCode(JsonElement category) =>
        category.TryGetProperty("name", out var name) && name.GetString() is { Length: > 0 } text
            ? text
            : category.GetProperty("patron_category_id").GetString()!;

    private static IReadOnlyList<string> Ids(PatronSearchResponse response) => [.. response.Patrons.Select(patron => patron.Id)];

    private static ListPage Page(int number, int size) =>
        ListPage.TryCreate(number, size, out var page) ? page : throw new ArgumentOutOfRangeException(nameof(number));

    private static async Task<PatronSearchResponse> SearchAsync(TestKohaHost host, string text, int page = 1, int pageSize = 50)
    {
        var result = await host.Resolve<SearchPatronsUseCase>()
            .ExecuteAsync(new SearchPatronsRequest(text, page, pageSize), TestContext.Current.CancellationToken)
            .WaitAsync(CheckLimit, TestContext.Current.CancellationToken);
        Assert.True(result.IsSuccess, $"Expected a result, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    /// <summary>Creates a patron in the test Koha's library with <c>addPatron</c>, and records it for the clean-up.</summary>
    private static async Task<int> CreateAsync(HttpClient client, TestKohaPatrons patrons, object fields)
    {
        var body = JsonSerializer.SerializeToNode(fields)!.AsObject();
        body["library_id"] = TestKohaHost.LibraryId;
        using var request = new HttpRequestMessage(HttpMethod.Post, "patrons") { Content = JsonContent.Create(body) };
        request.Headers.Add("x-confirm-not-duplicate", "1");
        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var patronId = (await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken)).GetProperty("patron_id").GetInt32();
        patrons.Created(patronId);
        return patronId;
    }

    private static async Task<IReadOnlyList<JsonElement>> ListAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        return [.. list.EnumerateArray()];
    }
}
