using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The check of brief 050, rule 4, against the test Koha (TS-013). It runs the use cases of Application with the Koha
/// integration, as Api does, adds a title whose title holds a part unique to the run, searches with that part, so that
/// titles that other sessions add cannot change the result, and deletes the title. It needs the item type <c>TEST</c>
/// (<c>koha-config.md</c>), and skips itself when the five MINIOASIS_TEST_KOHA_* variables are absent.
/// </summary>
[Trait("Category", "TestKoha")]
public sealed class LanguageSearchTestKohaChecks
{
    /// <summary>The one item type of the test Koha (<c>koha-config.md</c>).</summary>
    private const string MaterialType = "TEST";

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    /// <summary>
    /// Rule 4: a title in Chinese and Malay is found by the advanced search with the language <c>may</c>, and not with
    /// <c>eng</c>. Koha copies the languages into <c>collection_volume</c> only when the maintainer has mapped
    /// <c>041 $a</c> to <c>biblioitems.collectionvolume</c> (decision 3); until then the check says that this is not
    /// proven. The search that runs before that point shows that Koha accepts the condition on <c>collection_volume</c>.
    /// </summary>
    [Fact]
    public async Task Brief_050_rule_4_the_advanced_search_finds_a_title_by_the_code_of_its_language()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        var unique = "L" + TestKohaTitles.UniqueBarcode();
        var found = await AddTitleAsync(host, titles, $"CHECK050 {unique} Potter", ["chi", "may"]);

        // Koha answers the condition on collection_volume, whether or not the column is filled.
        await AdvancedSearchAsync(host, new TitleAdvancedSearchRequest { Title = unique, LanguageId = "may" });

        var languages = await titles.CollectionVolumeAsync(found);
        Assert.SkipUnless(
            languages is { Length: > 0 },
            "Not proven: the test Koha does not map 041 $a to biblioitems.collectionvolume (brief 050, decision 3).");
        Assert.Equal("chi | may", languages);

        Assert.Equal([found], Ids(await AdvancedSearchAsync(host, new TitleAdvancedSearchRequest { Title = unique, LanguageId = "may" })));
        Assert.Empty(Ids(await AdvancedSearchAsync(host, new TitleAdvancedSearchRequest { Title = unique, LanguageId = "eng" })));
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
                    NoAuthor = true,
                    LanguageIds = languageIds,
                },
                Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(added.IsSuccess, $"Expected a title, got {added.Error?.Definition.Code}.");
        titles.Created(added.Value.Id);
        return added.Value.Id;
    }

    private static async Task<TitleSearchResponse> AdvancedSearchAsync(TestKohaHost host, TitleAdvancedSearchRequest advanced)
    {
        var result = await host.Resolve<SearchTitlesUseCase>()
            .ExecuteAsync(new SearchTitlesRequest("", 1, 20, advanced), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected titles, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    private static IEnumerable<string> Ids(TitleSearchResponse response) => response.Titles.Select(title => title.Id);
}
