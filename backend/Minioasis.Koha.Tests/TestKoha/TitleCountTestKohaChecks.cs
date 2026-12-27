using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using System.Diagnostics;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The check of brief 010, part 3, rule 6, against the test Koha (TS-013). It runs the use cases of Application with the
/// Koha integration, as Api does, creates the three titles of <see cref="TitleSearchTestKohaChecks"/>, and deletes them.
/// It needs the item type <c>TEST</c> (<c>koha-config.md</c>), and skips itself when the five MINIOASIS_TEST_KOHA_*
/// variables are absent.
/// </summary>
[Trait("Category", "TestKoha")]
[Collection(WholeListCollection.Name)]
public sealed class TitleCountTestKohaChecks
{
    /// <summary>The one item type of the test Koha (<c>koha-config.md</c>).</summary>
    private const string MaterialType = "TEST";

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    /// <summary>
    /// Brief 010, part 3, rule 6: the count equals the number of titles that <c>searchTitles</c> returns over all pages,
    /// for a text, for part of a barcode (a condition on the copies, which Koha accepts only with the items embedded),
    /// for an advanced search of title fields only (asked without the items) and with a copy field, for a text that
    /// matches nothing, and for the empty text. The empty text counts every title of the test Koha, which other checks
    /// change while they run, so its total is compared only when the list held as many titles before the count as after
    /// it, and the comparison is tried up to three times.
    /// </summary>
    [Fact]
    public async Task Rule_010_6_counts_as_many_titles_as_the_search_returns_over_all_pages()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        var (unique, prince, _, _) = await TitleSearchTestKohaChecks.CreateTitlesAsync(titles);
        var part = (await titles.ItemsAsync(prince))[1].GetProperty("external_id").GetString()![1..].ToLowerInvariant();

        Assert.Equal((3, 3), await CountAndSearchAsync(host, unique, advanced: null));
        Assert.Equal((1, 1), await CountAndSearchAsync(host, $"{unique.ToLowerInvariant()} prince SAINT", advanced: null));
        Assert.Equal((1, 1), await CountAndSearchAsync(host, part, advanced: null));
        Assert.Equal((0, 0), await CountAndSearchAsync(host, $"{unique} nothing", advanced: null));
        Assert.Equal((3, 3), await CountAndSearchAsync(host, "", new TitleAdvancedSearchRequest { Title = unique, MaterialTypeId = MaterialType }));
        Assert.Equal((1, 1), await CountAndSearchAsync(host, "", new TitleAdvancedSearchRequest { Title = unique, CopyBarcode = part }));

        for (var attempt = 1; ; attempt++)
        {
            var before = await ListAsync(host, "  ", advanced: null);
            var (total, after) = await CountAndSearchAsync(host, "  ", advanced: null);
            if (before == after)
            {
                Assert.Equal(after, total);
                Assert.True(total >= 3, $"Expected at least the 3 titles of this check, counted {total}.");
                break;
            }

            Assert.True(attempt < 3, $"The test Koha held {before} titles before the count and {after} after it, three times.");
        }
    }

    /// <summary>
    /// The total of <c>countTitles</c>, and then the number of titles that <see cref="ListAsync"/> finds.
    /// </summary>
    private static async Task<(int Total, int Listed)> CountAndSearchAsync(
        TestKohaHost host,
        string text,
        TitleAdvancedSearchRequest? advanced)
    {
        var watch = Stopwatch.StartNew();
        ApplicationResult<TitleCountResponse> count = await host.Resolve<CountTitlesUseCase>()
            .ExecuteAsync(new CountTitlesRequest(text, advanced), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(count.IsSuccess, $"Expected a total, got {count.Error?.Definition.Code}.");
        TestContext.Current.TestOutputHelper?.WriteLine(
            $"Counted {count.Value.Total} titles for the text \"{text.Trim()}\"{(advanced is null ? "" : " and an advanced search")} in {watch.Elapsed.TotalSeconds:0.00} seconds.");
        return (count.Value.Total, await ListAsync(host, text, advanced));
    }

    /// <summary>
    /// The number of titles that <c>searchTitles</c> returns, page after page of 10, until a page says that no more
    /// follow.
    /// </summary>
    private static async Task<int> ListAsync(TestKohaHost host, string text, TitleAdvancedSearchRequest? advanced)
    {
        var listed = 0;
        for (var page = 1; ; page++)
        {
            ApplicationResult<TitleSearchResponse> result = await host.Resolve<SearchTitlesUseCase>()
                .ExecuteAsync(new SearchTitlesRequest(text, page, 10, advanced), Cancellation)
                .WaitAsync(CheckLimit, Cancellation);
            Assert.True(result.IsSuccess, $"Expected titles, got {result.Error?.Definition.Code}.");
            listed += result.Value.Titles.Count;
            if (!result.Value.HasMore)
            {
                return listed;
            }
        }
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;
}
