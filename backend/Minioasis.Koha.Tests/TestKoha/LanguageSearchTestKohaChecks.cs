using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The check of brief 050, rules 4 and 5, against the test Koha (TS-013). It runs the use cases of Application with the
/// Koha integration, as Api does, adds two titles whose titles hold a part unique to the run, searches with that part,
/// so that titles that other sessions add cannot change the result, and deletes the titles. It needs the item type
/// <c>TEST</c> (<c>koha-config.md</c>), and skips itself when the five MINIOASIS_TEST_KOHA_* variables are absent.
/// </summary>
[Trait("Category", "TestKoha")]
public sealed class LanguageSearchTestKohaChecks
{
    /// <summary>The one item type of the test Koha (<c>koha-config.md</c>).</summary>
    private const string MaterialType = "TEST";

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    /// <summary>
    /// Rules 4 and 5: a title in Chinese and Malay is found by the simple search with "malay", and with a word of its
    /// title and "chinese", and by the advanced search with the language <c>may</c>, but not with <c>eng</c>. Koha copies
    /// the languages into <c>collection_volume</c> only when the maintainer has mapped <c>041 $a</c> to
    /// <c>biblioitems.collectionvolume</c> (decision 4); until then the check says that this is not proven. The searches
    /// that run before that point show that Koha accepts the conditions on <c>collection_volume</c>.
    /// </summary>
    [Fact]
    public async Task Brief_050_rules_4_and_5_find_a_title_by_the_name_and_by_the_code_of_its_languages()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        var unique = "L" + TestKohaTitles.UniqueBarcode();
        var marker = unique.ToLowerInvariant();
        var found = await AddTitleAsync(host, titles, $"CHECK050 {unique} Potter", ["chi", "may"]);
        var other = await AddTitleAsync(host, titles, $"CHECK050 {unique} Kopi", ["eng"]);

        // Koha answers both kinds of condition on collection_volume, whether or not the column is filled.
        await SearchAsync(host, $"{marker} chinese");
        await AdvancedSearchAsync(host, new TitleAdvancedSearchRequest { Title = unique, LanguageId = "may" });

        var languages = await titles.CollectionVolumeAsync(found);
        Assert.SkipUnless(
            languages is { Length: > 0 },
            "Not proven: the test Koha does not map 041 $a to biblioitems.collectionvolume (brief 050, decision 4).");
        Assert.Equal("chi | may", languages);

        // Rule 4: the names of the languages, in any letter case, and never the code "may" (decision 3).
        Assert.Contains(found, Ids(await SearchAsync(host, "malay")));
        Assert.Equal([found], Ids(await SearchAsync(host, $"potter {marker} chinese")));
        Assert.Equal([found], Ids(await SearchAsync(host, $"{marker} MALAY")));
        Assert.Equal([other], Ids(await SearchAsync(host, $"{marker} english")));
        Assert.Empty(Ids(await SearchAsync(host, $"{marker} may")));

        // Rule 5: the language of the advanced search.
        Assert.Equal([found], Ids(await AdvancedSearchAsync(host, new TitleAdvancedSearchRequest { Title = unique, LanguageId = "may" })));
        Assert.Equal([other], Ids(await AdvancedSearchAsync(host, new TitleAdvancedSearchRequest { Title = unique, LanguageId = "eng" })));
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static async Task<string> AddTitleAsync(TestKohaHost host, TestKohaTitles titles, string title, string[] languageIds)
    {
        var added = await host.Resolve<AddTitleUseCase>()
            .ExecuteAsync(
                new AddTitleRequest
                {
                    Title = title,
                    MaterialTypeId = MaterialType,
                    NoIsbn = true,
                    LanguageIds = languageIds,
                },
                Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(added.IsSuccess, $"Expected a title, got {added.Error?.Definition.Code}.");
        titles.Created(added.Value.Id);
        return added.Value.Id;
    }

    private static Task<TitleSearchResponse> SearchAsync(TestKohaHost host, string text) =>
        RunAsync(host, new SearchTitlesRequest(text, 1, 20));

    private static Task<TitleSearchResponse> AdvancedSearchAsync(TestKohaHost host, TitleAdvancedSearchRequest advanced) =>
        RunAsync(host, new SearchTitlesRequest("", 1, 20, advanced));

    private static async Task<TitleSearchResponse> RunAsync(TestKohaHost host, SearchTitlesRequest request)
    {
        var result = await host.Resolve<SearchTitlesUseCase>()
            .ExecuteAsync(request, Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected titles, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    private static IEnumerable<string> Ids(TitleSearchResponse response) => response.Titles.Select(title => title.Id);
}
