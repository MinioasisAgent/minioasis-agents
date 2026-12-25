using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The three checks of brief 048, part 3, against the test Koha (TS-013). They run the use cases of Application with the
/// Koha integration, as Api does. Each check adds its own title, whose title holds a part unique to the run, and deletes
/// it. A search combines the ISSN with that part, so that titles that other sessions add with the same ISSN cannot change
/// the result. The checks need the item type <c>TEST</c> (<c>koha-config.md</c>), and skip themselves when the five
/// MINIOASIS_TEST_KOHA_* variables are absent.
/// </summary>
[Trait("Category", "TestKoha")]
public sealed class IssnTestKohaChecks
{
    /// <summary>The one item type of the test Koha (<c>koha-config.md</c>).</summary>
    private const string MaterialType = "TEST";

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rules_048_1_2_and_4_an_issn_typed_with_a_space_is_stored_in_022_a_and_read_back_with_its_hyphen()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        var unique = TestKohaTitles.UniqueBarcode();

        var titleId = await AddTitleAsync(host, titles, $"CHECK048 {unique} Serial", "0376 4583");

        Assert.Equal("0376-4583", Subfield(await titles.RecordAsync(titleId), "022", "a"));
        Assert.Equal("0376-4583", (await GetTitleAsync(host, titleId)).Issn);
    }

    [Fact]
    public async Task Rule_048_3_an_edit_with_an_empty_issn_removes_022()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        var unique = TestKohaTitles.UniqueBarcode();
        var name = $"CHECK048 {unique} Serial";
        var titleId = await AddTitleAsync(host, titles, name, "0376-4583");

        var updated = await host.Resolve<UpdateTitleUseCase>()
            .ExecuteAsync(
                new UpdateTitleRequest(titleId, new AddTitleRequest { Title = name, MaterialTypeId = MaterialType, NoIsbn = true, NoAuthor = true, LanguageIds = ["chi"], Issn = " " }),
                Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

        Assert.True(updated.IsSuccess, updated.Error?.Definition.Code);
        Assert.False(
            (await titles.RecordAsync(titleId)).GetProperty("fields").EnumerateArray().Any(field => field.TryGetProperty("022", out _)),
            "The record still holds a 022 field.");
        Assert.Null((await GetTitleAsync(host, titleId)).Issn);
    }

    [Fact]
    public async Task Rule_048_5_the_simple_search_and_the_issn_box_find_the_title_by_its_issn_with_or_without_the_hyphen()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        var unique = TestKohaTitles.UniqueBarcode();
        var titleId = await AddTitleAsync(host, titles, $"CHECK048 {unique} Serial", "0376-4583");

        foreach (var issn in new[] { "03764583", "0376-4583" })
        {
            Assert.Equal([titleId], await SearchAsync(host, new SearchTitlesRequest($"{unique} {issn}", 1, 20)));
            Assert.Equal(
                [titleId],
                await SearchAsync(host, new SearchTitlesRequest(string.Empty, 1, 20, new TitleAdvancedSearchRequest { Title = unique, Issn = issn })));
        }
    }

    private static async Task<string> AddTitleAsync(TestKohaHost host, TestKohaTitles titles, string name, string issn)
    {
        var result = await host.Resolve<AddTitleUseCase>()
            .ExecuteAsync(new AddTitleRequest { Title = name, MaterialTypeId = MaterialType, NoIsbn = true, NoAuthor = true, LanguageIds = ["chi"], Issn = issn }, Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected a title, got {result.Error?.Definition.Code}.");
        titles.Created(result.Value.Id);
        return result.Value.Id;
    }

    private static async Task<TitleResponse> GetTitleAsync(TestKohaHost host, string titleId)
    {
        var result = await host.Resolve<GetTitleUseCase>()
            .ExecuteAsync(new GetTitleRequest(titleId), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected the title, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    private static async Task<IEnumerable<string>> SearchAsync(TestKohaHost host, SearchTitlesRequest request)
    {
        ApplicationResult<TitleSearchResponse> result = await host.Resolve<SearchTitlesUseCase>()
            .ExecuteAsync(request, Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected titles, got {result.Error?.Definition.Code}.");
        return result.Value.Titles.Select(title => title.Id);
    }

    /// <summary>The first subfield <paramref name="code"/> of a field with <paramref name="tag"/>, or null.</summary>
    private static string? Subfield(JsonElement record, string tag, string code) =>
        record.GetProperty("fields").EnumerateArray()
            .Where(field => field.TryGetProperty(tag, out _))
            .SelectMany(field => field.GetProperty(tag).GetProperty("subfields").EnumerateArray())
            .Where(subfield => subfield.TryGetProperty(code, out _))
            .Select(subfield => subfield.GetProperty(code).GetString())
            .FirstOrDefault();
}
