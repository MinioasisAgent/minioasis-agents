using Minioasis.Application.CatalogueLists.Errors;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Requests;
using Minioasis.Application.CatalogueLists.Responses;
using Minioasis.Application.CatalogueLists.UseCases;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Requests;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;
using Minioasis.Application.Titles.UseCases;
using Xunit;

namespace Minioasis.Koha.Tests.TestKoha;

/// <summary>
/// The three checks of brief 026, part 3, against the test Koha (TS-013). They run the use cases of Application with
/// the Koha integration, as Api does. Each check creates its own vendors, and the third its own title and copy, and
/// deletes them all. The third needs the item type <c>TEST</c> (<c>koha-config.md</c>, section 7), and the service
/// account needs the permission <c>acquisition: vendors_manage</c>. The checks skip themselves when the five
/// MINIOASIS_TEST_KOHA_* variables are absent.
/// </summary>
[Trait("Category", "TestKoha")]
public sealed class CatalogueListTestKohaChecks
{
    /// <summary>The one item type of the test Koha (<c>koha-config.md</c>, section 7).</summary>
    private const string MaterialType = "TEST";

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    [Fact]
    public async Task Rules_1_and_3_a_search_finds_only_the_publishers_that_match_and_a_name_in_another_letter_case_is_refused()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var vendors = new TestKohaVendors(client);
        var token = TestKohaVendors.UniqueName("MOV");

        await AddAsync(host, vendors, CatalogueList.Publishers, $"{token} Beta Press");
        await AddAsync(host, vendors, CatalogueList.Publishers, $"{token} Alpha Press");
        await AddAsync(host, vendors, CatalogueList.Sources, $"{token} Alpha Shop");

        // Rule 1: every word must be in the name, without regard to letter case, and the source is not a publisher.
        var alpha = await SearchAsync(host, CatalogueList.Publishers, $"{token.ToLowerInvariant()} ALPHA", 1, 20);
        Assert.Equal(1, alpha.Total);
        Assert.Equal([$"{token} Alpha Press"], alpha.Entries.Select(entry => entry.Name));

        // The total counts only the publishers, and the pages follow the alphabetical order of the name.
        var first = await SearchAsync(host, CatalogueList.Publishers, token, 1, 1);
        var second = await SearchAsync(host, CatalogueList.Publishers, token, 2, 1);
        Assert.Equal((2, 2), (first.Total, second.Total));
        Assert.Equal(
            [$"{token} Alpha Press", $"{token} Beta Press"],
            first.Entries.Concat(second.Entries).Select(entry => entry.Name));

        // Rule 3: the same name in another letter case is refused, and Koha holds no second entry.
        var again = await host.Resolve<IAddCatalogueEntryUseCase>()
            .ExecuteAsync(new AddCatalogueEntryRequest(CatalogueList.Publishers, $" {token.ToUpperInvariant()} ALPHA PRESS "), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        AssertError(again, CatalogueListErrorDefinitions.NameInUse);
        Assert.Equal(2, (await SearchAsync(host, CatalogueList.Publishers, token, 1, 20)).Total);

        // Rule 3: a source may have the name of a publisher.
        await AddAsync(host, vendors, CatalogueList.Sources, $"{token} Alpha Press");
    }

    [Fact]
    public async Task Rule_4_a_publisher_removed_through_the_source_routes_is_not_found_and_remains()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var vendors = new TestKohaVendors(client);
        var publisher = await AddAsync(host, vendors, CatalogueList.Publishers, TestKohaVendors.UniqueName("MOV Rule 4 Press"));

        AssertError(await DeleteAsync(host, CatalogueList.Sources, publisher.Id), CatalogueListErrorDefinitions.NotFound);
        Assert.True(await vendors.ExistsAsync(publisher.Id));

        // Removing it through the publisher routes works once; the second removal finds it already gone.
        var removed = await DeleteAsync(host, CatalogueList.Publishers, publisher.Id);
        Assert.True(removed.IsSuccess, removed.Error?.Definition.Code);
        Assert.False(await vendors.ExistsAsync(publisher.Id));
        AssertError(await DeleteAsync(host, CatalogueList.Publishers, publisher.Id), CatalogueListErrorDefinitions.NotFound);
    }

    [Fact]
    public async Task Rule_5_a_copy_keeps_its_source_as_the_list_spells_it_also_after_the_entry_is_removed_and_loses_it_when_saved_without_one()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        await using var vendors = new TestKohaVendors(client);
        var name = TestKohaVendors.UniqueName("MOV 誠品書店 Book Fair");
        var source = await AddAsync(host, vendors, CatalogueList.Sources, name);
        var titleId = await titles.CreateRecordAsync($$$"""
            [
              {"245":{"ind1":"1","ind2":"0","subfields":[{"a":"Minioasis test Koha check of brief 026, {{{name}}}"}]}},
              {"942":{"ind1":" ","ind2":" ","subfields":[{"c":"{{{MaterialType}}}"}]}}
            ]
            """);
        var barcode = TestKohaTitles.UniqueBarcode();

        var added = await host.Resolve<IAddCopyUseCase>()
            .ExecuteAsync(CopyRequest(titleId, barcode, name.ToLowerInvariant()), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(added.IsSuccess, added.Error?.Definition.Code);
        Assert.Equal(name, added.Value.Source);
        Assert.Equal(name, Assert.Single((await GetTitleAsync(host, titleId)).Copies).Source);

        // The copy keeps a source that is no longer in the list (decision 2; rule 5).
        var removed = await DeleteAsync(host, CatalogueList.Sources, source.Id);
        Assert.True(removed.IsSuccess, removed.Error?.Definition.Code);
        var kept = await UpdateCopyAsync(host, titleId, added.Value.Id, barcode, name);
        Assert.True(kept.IsSuccess, kept.Error?.Definition.Code);
        Assert.Equal(name, Assert.Single((await GetTitleAsync(host, titleId)).Copies).Source);

        // Saved without a source, the copy has none.
        var cleared = await UpdateCopyAsync(host, titleId, added.Value.Id, barcode, source: null);
        Assert.True(cleared.IsSuccess, cleared.Error?.Definition.Code);
        Assert.Null(Assert.Single((await GetTitleAsync(host, titleId)).Copies).Source);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static AddCopyRequest CopyRequest(string titleId, string barcode, string? source) =>
        new(titleId)
        {
            Barcode = SubmittedField.Of(barcode),
            Source = source is null ? SubmittedField.Absent : SubmittedField.Of(source),
        };

    private static async Task<CatalogueEntryResponse> AddAsync(
        TestKohaHost host,
        TestKohaVendors vendors,
        CatalogueList list,
        string name)
    {
        var result = await host.Resolve<IAddCatalogueEntryUseCase>()
            .ExecuteAsync(new AddCatalogueEntryRequest(list, name), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected an entry, got {result.Error?.Definition.Code}.");
        vendors.Created(result.Value.Id);
        Assert.Equal(name, result.Value.Name);
        return result.Value;
    }

    private static async Task<CatalogueListPageResponse> SearchAsync(
        TestKohaHost host,
        CatalogueList list,
        string text,
        int page,
        int pageSize)
    {
        var result = await host.Resolve<ISearchCatalogueListUseCase>()
            .ExecuteAsync(new SearchCatalogueListRequest(list, text, page, pageSize), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected a page, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    private static Task<ApplicationResult<CatalogueEntryDeletedResponse>> DeleteAsync(
        TestKohaHost host,
        CatalogueList list,
        string id) =>
        host.Resolve<IDeleteCatalogueEntryUseCase>()
            .ExecuteAsync(new DeleteCatalogueEntryRequest(list, id), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    private static Task<ApplicationResult<CopyChangedResponse>> UpdateCopyAsync(
        TestKohaHost host,
        string titleId,
        string copyId,
        string barcode,
        string? source) =>
        host.Resolve<IUpdateCopyUseCase>()
            .ExecuteAsync(new UpdateCopyRequest(copyId, CopyRequest(titleId, barcode, source)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    private static async Task<TitleResponse> GetTitleAsync(TestKohaHost host, string titleId)
    {
        var result = await host.Resolve<IGetTitleUseCase>()
            .ExecuteAsync(new GetTitleRequest(titleId), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected the title, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    private static void AssertError<TResponse>(ApplicationResult<TResponse> result, ApplicationErrorDefinition expected)
        where TResponse : class =>
        Assert.True(
            !result.IsSuccess && ReferenceEquals(expected, result.Error.Definition),
            $"Expected {expected.Code}, got {(result.IsSuccess ? "success" : result.Error.Definition.Code)}.");
}
