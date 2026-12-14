using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Patrons.UseCases;

/// <summary>
/// Lists one page of the patrons, all of them, those found by card number, name, IC, or mobile number (brief 006,
/// part 3; brief 016, part 3), or those that meet every filled field of the advanced search (brief 025, part 3).
/// </summary>
/// <remarks>
/// The patron categories are read first, because a patron of a category of the category type "Staff" is never
/// returned (brief 006, rule 3; brief 016, rule 4) and the patron type name comes from the same list (brief 006,
/// rule 6). When that read fails, the search is not made, and nothing is returned in part (brief 006, rule 7). An
/// advanced search is ordered as a search with a text, and one with no field filled is the search with an empty text
/// (brief 025, rule 3). An advanced search whose card number box can match no card gives an empty page with a total
/// of 0, without a call to Koha (brief 025, rule 1; brief 006, rule 2.1).
/// </remarks>
public sealed class SearchPatronsUseCase(
    IListPatronCategoriesGateway categoriesGateway,
    ISearchPatronsGateway searchGateway) : IUseCase<SearchPatronsRequest, PatronSearchResponse>
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<PatronSearchResponse>> ExecuteAsync(
        SearchPatronsRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Text is null)
        {
            return Failure(PatronErrorDefinitions.InvalidRequest);
        }

        PatronAdvancedSearch? advanced = null;
        if (request.Advanced is not null)
        {
            if (request.Text.Trim().Length > 0)
            {
                return Failure(PatronErrorDefinitions.InvalidRequest);
            }

            if (PatronAdvancedSearch.TryCreate(request.Advanced, out advanced) is { } error)
            {
                return Failure(error);
            }
        }

        if (!PatronSearch.TryCreate(request.Text, out var search))
        {
            return Failure(PatronErrorDefinitions.InvalidSearch);
        }

        if (!ListPage.TryCreate(request.Page, request.PageSize, out var page))
        {
            return Failure(PatronErrorDefinitions.InvalidPage);
        }

        if (advanced is { MatchesNoPatron: true })
        {
            return ApplicationResult<PatronSearchResponse>.Success(new PatronSearchResponse(0, []));
        }

        var categories = await categoriesGateway.ListPatronCategoriesAsync(cancellationToken);
        if (!categories.IsListed)
        {
            return Failure(ListRules.ErrorOf(categories.Outcome));
        }

        var staffCodes = categories.Entries.Where(category => category.IsStaff).Select(category => category.Code).ToList();
        var result = advanced is { IsEmpty: false }
            ? await searchGateway.SearchPatronsAsync(advanced, staffCodes, PatronOrder.ByName, page, cancellationToken)
            : await searchGateway.SearchPatronsAsync(
                search,
                staffCodes,
                search.MatchesEveryPatron ? PatronOrder.NewestFirst : PatronOrder.ByName,
                page,
                cancellationToken);
        if (!result.IsListed)
        {
            return Failure(ListRules.ErrorOf(result.Outcome));
        }

        var types = new Dictionary<string, PatronCategory>(StringComparer.Ordinal);
        foreach (var category in categories.Entries)
        {
            types.TryAdd(category.Code, category);
        }

        return ApplicationResult<PatronSearchResponse>.Success(
            new PatronSearchResponse(result.Total, [.. result.Patrons.Select(patron => ToResponse(patron, types))]));
    }

    /// <summary>The status comes from the same answer and the same category list (brief 030, rule 2, and decision 8).</summary>
    private static PatronSummaryResponse ToResponse(FoundPatron patron, Dictionary<string, PatronCategory> types)
    {
        var type = types.GetValueOrDefault(patron.CategoryCode);
        return new(
            patron.Id,
            patron.CardNumber,
            patron.FirstName,
            patron.LastName,
            patron.ChineseName,
            patron.Ic,
            patron.Mobile,
            ListRules.NameOrCode(type?.Name, patron.CategoryCode),
            patron.Gender,
            patron.DateEnrolled,
            patron.ExpiryDate,
            patron.Expired,
            patron.Note,
            PatronStatusRules.Of(
                patron.Terminated ? new PatronTermination(null, null) : null,
                patron.Expired,
                patron.Balance,
                type?.DepositOrZero ?? 0).State);
    }

    private static ApplicationResult<PatronSearchResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<PatronSearchResponse>.Failure(
            new ApplicationError(definition, PatronOperationNames.Search, NoMetadata));
}
