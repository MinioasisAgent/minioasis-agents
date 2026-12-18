using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Koha.Generated.PatronCategories;
using Minioasis.Koha.Generated.PatronCategories.Contracts;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;

namespace Minioasis.Koha.Patrons.Adapters;

/// <summary>
/// Reads every patron category from Koha (<c>listPatronCategories</c>), those of the category type "Staff" included,
/// and translates Koha's answer (brief 003, part 3; ER-010).
/// </summary>
internal sealed class KohaListPatronCategoriesAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaListPatronCategoriesAdapter> logger) : IListPatronCategoriesGateway
{
    private const string Operation = "listPatronCategories";

    /// <summary>Koha's page size that returns every entry (brief 003, part 4).</summary>
    private const int EveryEntry = -1;

    /// <summary>Koha's category type "Staff".</summary>
    private const string StaffCategoryType = "S";

    /// <summary>
    /// Reads every category. A fee that is <c>null</c> or missing is 0, and one that is negative or too large for a
    /// decimal is not valid. The deposit is <c>no_issues_charge</c>, which Koha stores as a whole number (brief 030,
    /// rule 1): <c>null</c> or missing is no deposit, and one that is negative, has a fraction, or is too large for an
    /// <see cref="int"/> is not valid. The membership length is <c>enrolment_period</c> when that is a whole number
    /// above 0 that fits an <see cref="int"/>, and <c>null</c> otherwise (brief 004, part 3).
    /// </summary>
    public async Task<IReadOnlyList<PatronCategory>> ListPatronCategoriesAsync(CancellationToken cancellationToken)
    {
        var client = new GeneratedKohaPatronCategoryClient(httpClientFactory.CreateClient(KohaClientNames.Api))
        {
            BaseUrl = options.Value.ApiBaseAddress.AbsoluteUri,
        };

        IEnumerable<Patron_category?> categories;
        try
        {
            categories = await client.ListPatronCategoriesAsync(
                _match: null,
                _order_by: null,
                _page: null,
                _per_page: EveryEntry,
                q: null,
                x_koha_request_id: null,
                cancellationToken);
        }
        catch (KohaServiceException exception)
        {
            throw KohaFailures.Status(logger, Operation, exception.StatusCode);
        }

        var entries = new List<PatronCategory>();
        foreach (var category in categories)
        {
            if (category is null
                || string.IsNullOrEmpty(category.Patron_category_id)
                || category.Category_type is null
                || category.Enrolment_fee < 0
                || category.Enrolment_fee >= (double)decimal.MaxValue
                || (category.No_issues_charge is { } deposit && (deposit < 0 || deposit > int.MaxValue || Math.Floor(deposit) != deposit)))
            {
                throw KohaFailures.InvalidAnswer(logger, Operation, 200);
            }

            entries.Add(new PatronCategory(
                category.Patron_category_id,
                category.Name,
                (decimal)(category.Enrolment_fee ?? 0),
                IsStaff: category.Category_type == StaffCategoryType,
                MembershipMonths: category.Enrolment_period is { } period && period > 0 && period <= int.MaxValue && Math.Floor(period) == period
                    ? (int)period
                    : null,
                Deposit: (int?)category.No_issues_charge));
        }

        return entries;
    }
}
