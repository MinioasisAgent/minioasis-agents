using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Requests;
using Minioasis.Application.Titles.Responses;

namespace Minioasis.Application.Titles.UseCases;

/// <summary>
/// Lists one page of the titles, newest first, all of them, those found by title, author, or ISBN
/// (<c>searchTitles</c>, brief 010, part 3), or those that meet every filled field of the advanced search (brief 025,
/// part 3). An advanced search with no field filled is the search with an empty text. For each filled list field, the
/// list is searched first, and the titles are found by the numbers of at most 100 matching entries; a field that
/// matches no entry gives no titles, without the title search (brief 032, part 3, and decision 7).
/// </summary>
/// <remarks>
/// The material types are read first, because each title's material type name comes from that list (rule 5). When a
/// read fails, nothing is returned in part. The library system gives no total for its list of titles, so whether more
/// titles follow is found by reading the first title of the next page (rule 4; EX-014).
/// </remarks>
public sealed class SearchTitlesUseCase(
    IListMaterialTypesGateway materialTypesGateway,
    ISearchCatalogueListGateway listGateway,
    ISearchTitlesGateway searchGateway) : IUseCase<SearchTitlesRequest, TitleSearchResponse>
{
    /// <summary>The most entries of a list that one field uses (brief 032, decision 7).</summary>
    private const int MaximumListEntries = 100;

    public async Task<ApplicationResult<TitleSearchResponse>> ExecuteAsync(
        SearchTitlesRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Text is null)
        {
            return Failure(TitleErrorDefinitions.InvalidRequest);
        }

        TitleAdvancedSearch? advanced = null;
        if (request.Advanced is not null)
        {
            if (request.Text.Trim().Length > 0)
            {
                return Failure(TitleErrorDefinitions.InvalidRequest);
            }

            if (TitleAdvancedSearch.TryCreate(request.Advanced, out advanced) is { } error)
            {
                return Failure(error);
            }
        }

        if (!TitleSearch.TryCreate(request.Text, out var search))
        {
            return Failure(TitleErrorDefinitions.InvalidSearch);
        }

        if (!ListPage.TryCreate(request.Page, request.PageSize, out var page))
        {
            return Failure(TitleErrorDefinitions.InvalidPage);
        }

        if (advanced is { ListTexts.Count: > 0 })
        {
            var (listEntries, listError) = await ListEntriesAsync(advanced, cancellationToken);
            if (listError is not null)
            {
                return Failure(listError);
            }

            if (listEntries is null)
            {
                return ApplicationResult<TitleSearchResponse>.Success(new TitleSearchResponse(false, []));
            }

            advanced = advanced.WithListEntries(listEntries);
        }

        var materialTypes = await materialTypesGateway.ListMaterialTypesAsync(cancellationToken);
        if (!materialTypes.IsListed)
        {
            return Failure(ListRules.ErrorOf(materialTypes.Outcome));
        }

        Task<ListGatewayResult<FoundTitle>> ReadAsync(ListPage pageToRead) =>
            advanced is { IsEmpty: false }
                ? searchGateway.SearchTitlesAsync(advanced, pageToRead, cancellationToken)
                : searchGateway.SearchTitlesAsync(search, pageToRead, cancellationToken);

        var found = await ReadAsync(page);
        if (!found.IsListed)
        {
            return Failure(ListRules.ErrorOf(found.Outcome));
        }

        var hasMore = false;
        if (found.Entries.Count >= page.Size && FirstTitleOfNextPage(page) is { } next)
        {
            var following = await ReadAsync(next);
            if (!following.IsListed)
            {
                return Failure(ListRules.ErrorOf(following.Outcome));
            }

            hasMore = following.Entries.Count > 0;
        }

        var names = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var materialType in materialTypes.Entries)
        {
            names.TryAdd(materialType.Code, materialType.Description);
        }

        return ApplicationResult<TitleSearchResponse>.Success(
            new TitleSearchResponse(hasMore, [.. found.Entries.Select(title => ToResponse(title, names))]));
    }

    /// <summary>
    /// Searches the list of each filled list field for the first <see cref="MaximumListEntries"/> entries, in name
    /// order, whose name contains every word (brief 032, part 3). Returns the numbers for each field; <c>null</c>
    /// numbers without an error when a field matches no entry; or the error of brief 001 when a search failed.
    /// </summary>
    private async Task<(IReadOnlyList<TitleListCondition>? Entries, ApplicationErrorDefinition? Error)> ListEntriesAsync(
        TitleAdvancedSearch advanced,
        CancellationToken cancellationToken)
    {
        if (!ListPage.TryCreate(1, MaximumListEntries, out var firstEntries))
        {
            throw new InvalidOperationException("The page of list entries is not a valid page.");
        }

        var conditions = new List<TitleListCondition>();
        foreach (var text in advanced.ListTexts)
        {
            if (!CatalogueSearch.TryCreate(string.Join(' ', text.Words), out var search))
            {
                throw new InvalidOperationException("A filled list field is not a valid search of its list.");
            }

            var found = await listGateway.SearchCatalogueListAsync(ListOf(text.Field), search, firstEntries, cancellationToken);
            if (!found.IsListed)
            {
                return (null, ListRules.ErrorOf(found.Outcome));
            }

            if (found.Entries.Count == 0)
            {
                return (null, null);
            }

            conditions.Add(new TitleListCondition(text.Field, [.. found.Entries.Select(entry => entry.Id)]));
        }

        return (conditions, null);
    }

    private static CatalogueList ListOf(TitleListField field) => field switch
    {
        TitleListField.Publisher => CatalogueList.Publishers,
        TitleListField.Series => CatalogueList.Series,
        TitleListField.Tag => CatalogueList.Tags,
        TitleListField.CopySource => CatalogueList.Sources,
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, "A list field without a list."),
    };

    /// <summary>
    /// The page of one title that is the first title after <paramref name="page"/>: page number
    /// <c>page × pageSize + 1</c> with page size 1 (rule 4). <c>null</c> when that number does not fit in a 32-bit
    /// signed integer: the library system numbers its titles with such an integer, so no title can follow there.
    /// </summary>
    private static ListPage? FirstTitleOfNextPage(ListPage page)
    {
        var number = ((long)page.Number * page.Size) + 1;
        return number <= int.MaxValue && ListPage.TryCreate((int)number, 1, out var next) ? next : null;
    }

    /// <summary>One title of the page, with the checkouts of its copies together (brief 027, rule 3).</summary>
    private static TitleListEntryResponse ToResponse(FoundTitle title, Dictionary<string, string?> names)
    {
        var checkouts = CheckoutSummary.OfTitle(title.Copies);
        return new(
            title.Id.ToString(),
            title.Title,
            title.Author,
            title.Isbn,
            title.MaterialTypeCode is { } code ? ListRules.NameOrCode(names.GetValueOrDefault(code), code) : null,
            title.Copies.Count,
            title.LastModified,
            checkouts.Count,
            checkouts.LastDate);
    }

    private static ApplicationResult<TitleSearchResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<TitleSearchResponse>.Failure(
            new ApplicationError(definition, TitleOperationNames.Search, TitleRules.NoMetadata));
}
