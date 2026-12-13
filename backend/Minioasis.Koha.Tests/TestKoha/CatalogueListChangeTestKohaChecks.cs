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
/// The checks of brief 033, part 3, against the test Koha (TS-013): a rename shows on the title at once, and an entry
/// that a title or a copy uses is not removed until nothing uses it. They run the use cases of Application with the
/// Koha integration, as Api does. Each check creates its own vendors, title, and copy, and deletes them all. They need
/// the item type <c>TEST</c> (<c>koha-config.md</c>) and the permission <c>acquisition: vendors_manage</c>, and skip
/// themselves when the five MINIOASIS_TEST_KOHA_* variables are absent.
/// </summary>
[Trait("Category", "TestKoha")]
public sealed class CatalogueListChangeTestKohaChecks
{
    /// <summary>The one item type of the test Koha (<c>koha-config.md</c>).</summary>
    private const string MaterialType = "TEST";

    private static readonly TimeSpan CheckLimit = TimeSpan.FromSeconds(120);

    private readonly TestKohaSettings? settings = TestKohaSettings.FromEnvironment();

    [Fact]
    public async Task A_renamed_series_shows_on_the_title_and_a_series_or_publisher_in_use_is_removed_only_once_unused()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        await using var vendors = new TestKohaVendors(client);
        var unique = TestKohaTitles.UniqueBarcode();
        var series = await AddAsync(host, vendors, CatalogueList.Series, $"MOV 現代詩叢 {unique}");
        var other = await AddAsync(host, vendors, CatalogueList.Series, $"MOV Other Series {unique}");
        var publisher = await AddAsync(host, vendors, CatalogueList.Publishers, $"MOV 聯經 {unique}");
        var title = $"Minioasis test Koha check of brief 033, series, {unique}";
        var titleId = await AddTitleAsync(host, titles, Title(title, publisher.Id, series.Id));

        // Rule 2: the name of another series, in another letter case, is refused, and the series keeps its name.
        AssertError(
            await RenameAsync(host, CatalogueList.Series, series.Id, other.Name.ToUpperInvariant()),
            CatalogueListErrorDefinitions.NameInUse);

        // Decision 1: the rename writes the name only. The series keeps its type, and the title shows the new name.
        var newName = $"MOV 現代詩叢 新版 {unique}";
        var renamed = await RenameAsync(host, CatalogueList.Series, series.Id, $" {newName} ");
        Assert.True(renamed.IsSuccess, renamed.Error?.Definition.Code);
        Assert.Equal(new CatalogueEntryResponse(series.Id, newName), renamed.Value);
        Assert.Equal(new ListValueResponse(series.Id, newName, InList: true), (await GetTitleAsync(host, titleId)).Series);
        var listed = await SearchAsync(host, CatalogueList.Series, newName);
        Assert.Equal([new CatalogueEntryResponse(series.Id, newName)], listed.Entries);

        // Rule 2: the series' own name in another letter case is allowed.
        var recased = await RenameAsync(host, CatalogueList.Series, series.Id, newName.ToLowerInvariant());
        Assert.True(recased.IsSuccess, recased.Error?.Definition.Code);
        newName = newName.ToLowerInvariant();

        // Rule 3: the series and the publisher that the title uses are not removed.
        var refused = await DeleteAsync(host, CatalogueList.Series, series.Id);
        AssertError(refused, CatalogueListErrorDefinitions.InUse);
        Assert.Equal(newName, refused.Error!.Metadata["name"]);
        AssertError(await DeleteAsync(host, CatalogueList.Publishers, publisher.Id), CatalogueListErrorDefinitions.InUse);
        Assert.True(await vendors.ExistsAsync(series.Id));
        Assert.True(await vendors.ExistsAsync(publisher.Id));

        // Once the title no longer uses them, each is removed.
        var updated = await UpdateTitleAsync(host, titleId, Title(title, publisherId: null, seriesId: null));
        Assert.True(updated.IsSuccess, updated.Error?.Definition.Code);
        var removedSeries = await DeleteAsync(host, CatalogueList.Series, series.Id);
        Assert.True(removedSeries.IsSuccess, removedSeries.Error?.Definition.Code);
        var removedPublisher = await DeleteAsync(host, CatalogueList.Publishers, publisher.Id);
        Assert.True(removedPublisher.IsSuccess, removedPublisher.Error?.Definition.Code);
        Assert.False(await vendors.ExistsAsync(series.Id));
        Assert.False(await vendors.ExistsAsync(publisher.Id));
    }

    [Fact]
    public async Task A_source_that_a_copy_uses_is_removed_only_once_the_copy_no_longer_uses_it()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        await using var vendors = new TestKohaVendors(client);
        var unique = TestKohaTitles.UniqueBarcode();
        var source = await AddAsync(host, vendors, CatalogueList.Sources, $"MOV 誠品書店 {unique}");
        var titleId = await AddTitleAsync(
            host,
            titles,
            Title($"Minioasis test Koha check of brief 033, source, {unique}", publisherId: null, seriesId: null));
        var barcode = TestKohaTitles.UniqueBarcode();
        var copy = await host.Resolve<IAddCopyUseCase>()
            .ExecuteAsync(CopyRequest(titleId, barcode, source.Id), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(copy.IsSuccess, copy.Error?.Definition.Code);

        // Rule 3: the source that the copy uses is not removed.
        var refused = await DeleteAsync(host, CatalogueList.Sources, source.Id);
        AssertError(refused, CatalogueListErrorDefinitions.InUse);
        Assert.Equal(source.Name, refused.Error!.Metadata["name"]);
        Assert.True(await vendors.ExistsAsync(source.Id));

        // Once the copy has no source, the source is removed.
        var cleared = await host.Resolve<IUpdateCopyUseCase>()
            .ExecuteAsync(new UpdateCopyRequest(copy.Value.Id, CopyRequest(titleId, barcode, sourceId: null)), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(cleared.IsSuccess, cleared.Error?.Definition.Code);
        var removed = await DeleteAsync(host, CatalogueList.Sources, source.Id);
        Assert.True(removed.IsSuccess, removed.Error?.Definition.Code);
        Assert.False(await vendors.ExistsAsync(source.Id));
    }

    /// <summary>
    /// Rule 3 for a tag, whose number Koha finds in <c>collection_title</c> only when the maintainer has mapped
    /// <c>690 $a</c> to <c>biblioitems.collectiontitle</c> (brief 032, decision 4); until then the check says that this
    /// is not proven. The title holds a second tag, so that the check shows that one tag's number does not match
    /// another's.
    /// </summary>
    [Fact]
    public async Task A_tag_that_a_title_uses_is_removed_only_once_the_title_no_longer_uses_it()
    {
        Assert.SkipWhen(settings is null, TestKohaSettings.SkipReason);
        using var host = new TestKohaHost(settings!);
        using var client = host.CreateApiClient();
        await using var titles = new TestKohaTitles(client);
        await using var vendors = new TestKohaVendors(client);
        var unique = TestKohaTitles.UniqueBarcode();
        var tag = await AddAsync(host, vendors, CatalogueList.Tags, $"MOV Poetry {unique}");
        var kept = await AddAsync(host, vendors, CatalogueList.Tags, $"MOV 拼音 {unique}");
        var title = $"Minioasis test Koha check of brief 033, tag, {unique}";
        var titleId = await AddTitleAsync(host, titles, Title(title, publisherId: null, seriesId: null, tagIds: [kept.Id, tag.Id]));

        Assert.SkipUnless(
            await titles.CollectionTitleAsync(titleId) is { Length: > 0 },
            "Not proven: the test Koha does not map 690 $a to biblioitems.collectiontitle (brief 032, decision 4).");

        // Rule 3: the tag that the title uses is not removed.
        var refused = await DeleteAsync(host, CatalogueList.Tags, tag.Id);
        AssertError(refused, CatalogueListErrorDefinitions.InUse);
        Assert.Equal(tag.Name, refused.Error!.Metadata["name"]);
        Assert.True(await vendors.ExistsAsync(tag.Id));

        // Once the title holds only the other tag, the tag is removed, and the other tag is still in use.
        var updated = await UpdateTitleAsync(host, titleId, Title(title, publisherId: null, seriesId: null, tagIds: [kept.Id]));
        Assert.True(updated.IsSuccess, updated.Error?.Definition.Code);
        var removed = await DeleteAsync(host, CatalogueList.Tags, tag.Id);
        Assert.True(removed.IsSuccess, removed.Error?.Definition.Code);
        Assert.False(await vendors.ExistsAsync(tag.Id));
        AssertError(await DeleteAsync(host, CatalogueList.Tags, kept.Id), CatalogueListErrorDefinitions.InUse);
    }

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static AddTitleRequest Title(string title, string? publisherId, string? seriesId, string[]? tagIds = null) =>
        new()
        {
            Title = SubmittedField.Of(title),
            MaterialTypeId = SubmittedField.Of(MaterialType),
            NoIsbn = true,
            PublisherId = publisherId is null ? SubmittedField.Absent : SubmittedField.Of(publisherId),
            SeriesId = seriesId is null ? SubmittedField.Absent : SubmittedField.Of(seriesId),
            TagIds = SubmittedTextList.Of(tagIds ?? []),
        };

    private static AddCopyRequest CopyRequest(string titleId, string barcode, string? sourceId) =>
        new(titleId)
        {
            Barcode = SubmittedField.Of(barcode),
            SourceId = sourceId is null ? SubmittedField.Absent : SubmittedField.Of(sourceId),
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
        return result.Value;
    }

    private static async Task<string> AddTitleAsync(TestKohaHost host, TestKohaTitles titles, AddTitleRequest request)
    {
        var added = await host.Resolve<IAddTitleUseCase>()
            .ExecuteAsync(request, Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(added.IsSuccess, $"Expected a title, got {added.Error?.Definition.Code}.");
        titles.Created(added.Value.Id);
        return added.Value.Id;
    }

    private static Task<ApplicationResult<TitleChangedResponse>> UpdateTitleAsync(TestKohaHost host, string titleId, AddTitleRequest fields) =>
        host.Resolve<IUpdateTitleUseCase>()
            .ExecuteAsync(new UpdateTitleRequest(titleId, fields), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    private static async Task<TitleResponse> GetTitleAsync(TestKohaHost host, string titleId)
    {
        var result = await host.Resolve<IGetTitleUseCase>()
            .ExecuteAsync(new GetTitleRequest(titleId), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected the title, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    private static async Task<CatalogueListPageResponse> SearchAsync(TestKohaHost host, CatalogueList list, string text)
    {
        var result = await host.Resolve<ISearchCatalogueListUseCase>()
            .ExecuteAsync(new SearchCatalogueListRequest(list, text, 1, 20), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);
        Assert.True(result.IsSuccess, $"Expected a page, got {result.Error?.Definition.Code}.");
        return result.Value;
    }

    private static Task<ApplicationResult<CatalogueEntryResponse>> RenameAsync(
        TestKohaHost host,
        CatalogueList list,
        string id,
        string name) =>
        host.Resolve<IRenameCatalogueEntryUseCase>()
            .ExecuteAsync(new RenameCatalogueEntryRequest(list, id, name), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    private static Task<ApplicationResult<CatalogueEntryDeletedResponse>> DeleteAsync(
        TestKohaHost host,
        CatalogueList list,
        string id) =>
        host.Resolve<IDeleteCatalogueEntryUseCase>()
            .ExecuteAsync(new DeleteCatalogueEntryRequest(list, id), Cancellation)
            .WaitAsync(CheckLimit, Cancellation);

    private static void AssertError<TResponse>(ApplicationResult<TResponse> result, ApplicationErrorDefinition expected)
        where TResponse : class =>
        Assert.True(
            !result.IsSuccess && ReferenceEquals(expected, result.Error.Definition),
            $"Expected {expected.Code}, got {(result.IsSuccess ? "success" : result.Error.Definition.Code)}.");
}
