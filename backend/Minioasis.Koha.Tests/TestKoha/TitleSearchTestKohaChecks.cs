using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using System.Globalization;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The checks of brief 010, part 3, rules 1, 3, and 4, against the test Koha (TS-013). They run the use case of
/// Application with the Koha integration, as Api does. Each check creates three titles whose titles start with
/// "CHECK010 " and hold a part unique to the run, searches with that part, so that titles that other sessions add
/// cannot change the result, and deletes the titles. They need the item type <c>TEST</c> (<c>koha-config.md</c>,
/// section 7), and skip themselves when the five MINIOASIS_TEST_KOHA_* variables are absent.
/// </summary>
[Trait("Category", "TestKoha")]
public sealed class TitleSearchTestKohaChecks
{
    /// <summary>The one item type of the test Koha (<c>koha-config.md</c>, section 7).</summary>
    private const string MaterialType = "TEST";

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    [Fact]
    public async Task Rule_010_1_finds_every_word_in_the_title_author_or_isbn_without_regard_to_case_or_isbn_hyphens()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        var (unique, prince, kopi, poems) = await CreateTitlesAsync(titles);
        var marker = unique.ToLowerInvariant();

        // Two words that match different fields: "prince" the title, "SAINT" the author, each in another letter case.
        Assert.Equal([prince], Ids(await SearchAsync(host, $"check010 {marker} prince SAINT", 1, 20)));
        // The ISBN is stored without hyphens; the hyphens of a word are ignored for it, and its letter case too.
        Assert.Equal([prince], Ids(await SearchAsync(host, $"{marker} 978-0-15601", 1, 20)));
        Assert.Equal([kopi], Ids(await SearchAsync(host, $"{marker} 957-08-1234-x", 1, 20)));
        Assert.Equal([poems], Ids(await SearchAsync(host, $"{marker} 智成", 1, 20)));
        // Every word must match: "prince" is in one title and "lat" is the author of another.
        Assert.Empty(Ids(await SearchAsync(host, $"{marker} prince lat", 1, 20)));
        // A word holding % or _ matches only itself.
        Assert.Empty(Ids(await SearchAsync(host, $"{marker} Little_Prince", 1, 20)));
    }

    [Fact]
    public async Task Rules_010_3_and_4_order_by_the_highest_number_and_say_whether_more_titles_follow()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        var (unique, prince, kopi, poems) = await CreateTitlesAsync(titles);

        var whole = await SearchAsync(host, unique, 1, 3);
        Assert.Equal([poems, kopi, prince], Ids(whole));
        Assert.False(whole.HasMore);
        var first = whole.Titles[2];
        Assert.Equal(("Saint-Exupéry", "9780156012195", 2), (first.Author, first.Isbn, first.CopyCount));
        Assert.False(string.IsNullOrEmpty(first.MaterialTypeName));
        Assert.NotNull(first.LastModified);
        Assert.Equal((0, (DateOnly?)null), (first.CheckoutCount, first.LastCheckout));

        var pageOne = await SearchAsync(host, unique, 1, 2);
        Assert.Equal([poems, kopi], Ids(pageOne));
        Assert.True(pageOne.HasMore);

        var pageTwo = await SearchAsync(host, unique, 2, 2);
        Assert.Equal([prince], Ids(pageTwo));
        Assert.False(pageTwo.HasMore);

        var pastTheEnd = await SearchAsync(host, unique, 3, 2);
        Assert.Empty(pastTheEnd.Titles);
        Assert.False(pastTheEnd.HasMore);

        // An empty text lists every title, newest first: whatever other sessions add, the first title is at least as
        // new as the newest title of this check, and the titles of this check follow it.
        var newest = await SearchAsync(host, "  ", 1, 1);
        Assert.True(int.Parse(Assert.Single(newest.Titles).Id, CultureInfo.InvariantCulture) >= int.Parse(poems, CultureInfo.InvariantCulture));
        Assert.True(newest.HasMore);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    /// <summary>
    /// Creates three titles, in this order: "The Little Prince" by "Saint-Exupéry" with two copies, a title by "Lat"
    /// whose ISBN ends in X, and a title by "羅智成" without an ISBN. Each title starts with "CHECK010 " and the part
    /// unique to the run.
    /// </summary>
    private static async Task<(string Unique, string Prince, string Kopi, string Poems)> CreateTitlesAsync(TestKohaTitles titles)
    {
        var unique = "C" + TestKohaTitles.UniqueBarcode();
        var prince = await titles.CreateRecordAsync(Fields($"CHECK010 {unique} The Little Prince", "Saint-Exupéry", "9780156012195"));
        await titles.CreateItemAsync(prince, MaterialType);
        await titles.CreateItemAsync(prince, MaterialType);
        var kopi = await titles.CreateRecordAsync(Fields($"CHECK010 {unique} Kopi Book", "Lat", "957081234X"));
        var poems = await titles.CreateRecordAsync(Fields($"CHECK010 {unique} 光之書", "羅智成", isbn: null));
        return (unique, prince, kopi, poems);
    }

    /// <summary>The MARC-in-JSON fields in which brief 013 stores the ISBN, the author, the title, and the material type.</summary>
    private static string Fields(string title, string author, string? isbn)
    {
        var fields = new List<object>();
        if (isbn is not null)
        {
            fields.Add(Field("020", ' ', ' ', isbn));
        }

        fields.Add(Field("100", '1', ' ', author));
        fields.Add(Field("245", '1', '0', title));
        fields.Add(new Dictionary<string, object>
        {
            ["942"] = new { ind1 = " ", ind2 = " ", subfields = new[] { new Dictionary<string, string> { ["c"] = MaterialType } } },
        });
        return JsonSerializer.Serialize(fields);
    }

    private static Dictionary<string, object> Field(string tag, char ind1, char ind2, string value) =>
        new()
        {
            [tag] = new
            {
                ind1 = ind1.ToString(),
                ind2 = ind2.ToString(),
                subfields = new[] { new Dictionary<string, string> { ["a"] = value } },
            },
        };

    private static async Task<TitleSearchResponse> SearchAsync(TestKohaHost host, string text, int page, int pageSize)
    {
        ApplicationResult<TitleSearchResponse> result = await host.Resolve<ISearchTitlesUseCase>()
            .ExecuteAsync(new SearchTitlesRequest(text, page, pageSize), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected titles, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    private static IEnumerable<string> Ids(TitleSearchResponse response) => response.Titles.Select(title => title.Id);
}
