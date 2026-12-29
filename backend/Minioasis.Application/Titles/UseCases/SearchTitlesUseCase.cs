using Minioasis.Application.CatalogueLists.Abstractions;
using Minioasis.Application.Reservations.UseCases;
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
/// The material types are read before the titles, because each title's material type name comes from that list (rule 5).
/// When a read fails, nothing is returned in part. The library system gives no total for its list of titles, so whether
/// more titles follow is found by reading the first title of the next page (rule 4; EX-014). The copies that current
/// reservations name are read once for each search, because such a copy is not on the shelf (rule 7). That read runs at the
/// same time as the others, which follow each other, so that a search sends at most 2 requests at once. The test Koha
/// answers only 2 at once (brief 010, rule 6).
/// </remarks>
public sealed class SearchTitlesUseCase(
    IListMaterialTypesGateway materialTypesGateway,
    ISearchCatalogueListGateway listGateway,
    ISearchTitlesGateway searchGateway,
    IListReservedCopiesGateway reservedCopiesGateway) : IUseCase<SearchTitlesRequest, TitleSearchResponse>
{
    public Task<ApplicationResult<TitleSearchResponse>> ExecuteAsync(
        SearchTitlesRequest request,
        CancellationToken cancellationToken) => ExecuteAsync(request, countOnShelf: true, cancellationToken);

    /// <summary>
    /// The same search. When <paramref name="countOnShelf"/> is <c>false</c>, the reservations are not read, and each
    /// title's <see cref="TitleListEntryResponse.OnShelfCount"/> is <c>null</c>. The patrons' Telegram bot searches in
    /// this way, because it does not show the count.
    /// </summary>
    public async Task<ApplicationResult<TitleSearchResponse>> ExecuteAsync(
        SearchTitlesRequest request,
        bool countOnShelf,
        CancellationToken cancellationToken)
    {
        if (request.Text is null || request.Page is not { } pageNumber || request.PageSize is not { } pageSize)
        {
            return Failure(RequestErrorDefinitions.InvalidRequest);
        }

        if (TitleSearchRules.Check(request.Text, request.Advanced, out var search, out var advanced) is { } error)
        {
            return Failure(error);
        }

        if (!ListPage.TryCreate(pageNumber, pageSize, out var page))
        {
            return Failure(TitleErrorDefinitions.InvalidPage);
        }

        if (advanced is { ListTexts.Count: > 0 })
        {
            advanced = await TitleSearchRules.WithListEntriesAsync(listGateway, advanced, cancellationToken);
            if (advanced is null)
            {
                return ApplicationResult<TitleSearchResponse>.Success(new TitleSearchResponse(false, []));
            }
        }

        Task<IReadOnlyList<FoundTitle>> ReadAsync(ListPage pageToRead) =>
            advanced is { IsEmpty: false }
                ? searchGateway.SearchTitlesAsync(advanced, pageToRead, cancellationToken)
                : searchGateway.SearchTitlesAsync(search!, pageToRead, cancellationToken);

        var reservedCopiesRead = countOnShelf ? reservedCopiesGateway.ListReservedCopiesAsync(cancellationToken) : null;
        var titlesRead = ReadTitlesAsync(ReadAsync, page, cancellationToken);

        // This waits for both reads, also when one of them fails, so that no failure stays unobserved.
        await Task.WhenAll(titlesRead, reservedCopiesRead ?? Task.CompletedTask);
        var (materialTypes, found, hasMore) = await titlesRead;
        var reservedCopies = reservedCopiesRead is null ? null : await reservedCopiesRead;

        var names = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var materialType in materialTypes)
        {
            names.TryAdd(materialType.Code, materialType.Description);
        }

        return ApplicationResult<TitleSearchResponse>.Success(
            new TitleSearchResponse(hasMore, [.. found.Select(title => ToResponse(title, names, reservedCopies))]));
    }

    /// <summary>
    /// Reads the material types, then the titles of <paramref name="page"/>, then whether more titles follow (rule 4).
    /// </summary>
    private async Task<(IReadOnlyList<CatalogueValue> MaterialTypes, IReadOnlyList<FoundTitle> Found, bool HasMore)> ReadTitlesAsync(
        Func<ListPage, Task<IReadOnlyList<FoundTitle>>> readAsync,
        ListPage page,
        CancellationToken cancellationToken)
    {
        var materialTypes = await materialTypesGateway.ListMaterialTypesAsync(cancellationToken);
        var found = await readAsync(page);

        // Rule 4: the first title after the page is page number page × pageSize + 1 with page size 1. When that number
        // does not fit in a 32-bit signed integer, no title can follow, because the library system numbers its titles
        // with such an integer.
        var nextNumber = ((long)page.Number * page.Size) + 1;
        var hasMore = found.Count >= page.Size
            && nextNumber <= int.MaxValue
            && ListPage.TryCreate((int)nextNumber, 1, out var next)
            && (await readAsync(next)).Count > 0;
        return (materialTypes, found, hasMore);
    }

    /// <summary>
    /// One title of the page, with the checkouts of its copies together (brief 027, rule 3), and with the number of its
    /// copies on the shelf (rule 7) when <paramref name="reservedCopies"/> is given.
    /// </summary>
    private static TitleListEntryResponse ToResponse(
        FoundTitle title,
        Dictionary<string, string?> names,
        IReadOnlySet<int>? reservedCopies)
    {
        var checkouts = CheckoutSummary.OfTitle(title.Copies.Select(copy => copy.Checkouts));
        return new(
            title.Id.ToString(),
            title.Title,
            title.Author,
            title.Isbn,
            title.MaterialTypeCode is { } code ? ListRules.NameOrCode(names.GetValueOrDefault(code), code) : null,
            title.Copies.Count,
            reservedCopies is null
                ? null
                : title.Copies.Count(copy => ReservationRules.IsOnShelf(copy.Copy, reservedCopies.Contains(copy.Copy.ItemId.Value))),
            title.LastModified,
            checkouts.Count,
            checkouts.LastDate);
    }

    private static ApplicationResult<TitleSearchResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<TitleSearchResponse>.Failure(
            new ApplicationError(definition, TitleRules.NoMetadata));
}
