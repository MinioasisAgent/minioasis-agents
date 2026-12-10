using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;

namespace Minioasis.Application.Patrons.UseCases;

/// <summary>
/// Finds patrons by card number, name, IC, or mobile number (brief 006, part 3).
/// </summary>
/// <remarks>
/// The patron categories are read first, because a patron of a category of the category type "Staff" is never
/// returned (rule 3) and the patron type name comes from the same list (rule 6). When that read fails, the search is
/// not made, and nothing is returned in part (rule 7).
/// </remarks>
internal sealed class SearchPatronsUseCase(
    IListPatronCategoriesGateway categoriesGateway,
    ISearchPatronsGateway searchGateway) : ISearchPatronsUseCase
{
    /// <summary>The most patrons that one answer returns (rule 4).</summary>
    public const int MaximumPatrons = 50;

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

        if (!PatronSearch.TryCreate(request.Text, out var search))
        {
            return Failure(PatronErrorDefinitions.InvalidSearch);
        }

        var categories = await categoriesGateway.ListPatronCategoriesAsync(cancellationToken);
        if (!categories.IsListed)
        {
            return Failure(ListRules.ErrorOf(categories.Outcome));
        }

        var staffCodes = categories.Entries.Where(category => category.IsStaff).Select(category => category.Code).ToList();
        var result = await searchGateway.SearchPatronsAsync(search, staffCodes, MaximumPatrons, cancellationToken);
        if (!result.IsListed)
        {
            return Failure(ListRules.ErrorOf(result.Outcome));
        }

        var names = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var category in categories.Entries)
        {
            names.TryAdd(category.Code, category.Name);
        }

        return ApplicationResult<PatronSearchResponse>.Success(
            new PatronSearchResponse(result.Total, [.. result.Patrons.Select(patron => ToResponse(patron, names))]));
    }

    private static PatronSummaryResponse ToResponse(FoundPatron patron, Dictionary<string, string?> names) =>
        new(
            patron.Id,
            patron.CardNumber,
            patron.FirstName,
            patron.LastName,
            patron.ChineseName,
            patron.Ic,
            patron.Mobile,
            ListRules.NameOrCode(names.GetValueOrDefault(patron.CategoryCode), patron.CategoryCode),
            patron.ExpiryDate,
            patron.Expired);

    private static ApplicationResult<PatronSearchResponse> Failure(ApplicationErrorDefinition definition) =>
        ApplicationResult<PatronSearchResponse>.Failure(
            new ApplicationError(definition, PatronOperationNames.Search, NoMetadata));
}
