using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Shared.Results;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Generated.PatronCategories;
using Minioasis.Koha.Generated.PatronCategories.Contracts;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;

namespace Minioasis.Koha.Patrons.Adapters;

/// <summary>
/// Reads every patron category from Koha (<c>listPatronCategories</c>), those of the category type "Staff" included,
/// and translates Koha's answer into an outcome (brief 003, part 3; ER-010).
/// </summary>
internal sealed partial class KohaListPatronCategoriesAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaListPatronCategoriesAdapter> logger) : IListPatronCategoriesGateway
{
    /// <summary>Koha's page size that returns every entry (brief 003, part 4).</summary>
    private const int EveryEntry = -1;

    /// <summary>Koha's category type "Staff".</summary>
    private const string StaffCategoryType = "S";

    public async Task<ListGatewayResult<PatronCategory>> ListPatronCategoriesAsync(CancellationToken cancellationToken)
    {
        var client = new GeneratedKohaPatronCategoryClient(httpClientFactory.CreateClient(KohaClientNames.Api))
        {
            BaseUrl = options.Value.ApiBaseAddress.AbsoluteUri,
        };

        try
        {
            var categories = await client.ListPatronCategoriesAsync(
                _match: null,
                _order_by: null,
                _page: null,
                _per_page: EveryEntry,
                q: null,
                x_koha_request_id: null,
                cancellationToken);
            return ToResult(categories);
        }
        catch (KohaServiceException exception)
        {
            return Failed(KohaStatusFailureMapper.ToFailure(exception.StatusCode), exception.StatusCode);
        }
        catch (KohaAuthenticationException)
        {
            return Failed(KohaFailure.AuthenticationFailed, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return Failed(KohaFailure.Unavailable, statusCode: null);
        }
        catch (TimeoutException)
        {
            return Failed(KohaFailure.Unavailable, statusCode: null);
        }
    }

    private ListGatewayResult<PatronCategory> ToResult(IEnumerable<Patron_category?> categories)
    {
        var entries = new List<PatronCategory>();
        foreach (var category in categories)
        {
            if (category is null
                || string.IsNullOrEmpty(category.Patron_category_id)
                || category.Category_type is null
                || !TryReadFee(category.Enrolment_fee, out var fee)
                || !TryReadDeposit(category.No_issues_charge, out var deposit))
            {
                return Failed(KohaFailure.InvalidResponse, statusCode: 200);
            }

            entries.Add(new PatronCategory(
                category.Patron_category_id,
                category.Name,
                fee,
                IsStaff: category.Category_type == StaffCategoryType,
                MembershipMonths: MembershipMonthsOf(category.Enrolment_period),
                Deposit: deposit));
        }

        return ListGatewayResult<PatronCategory>.Listed(entries);
    }

    /// <summary>
    /// A fee that is <c>null</c> or missing is 0. One that is negative, or too large for a decimal, is not valid.
    /// </summary>
    private static bool TryReadFee(double? kohaFee, out decimal fee)
    {
        fee = 0m;
        if (kohaFee is null)
        {
            return true;
        }

        if (kohaFee < 0 || kohaFee >= (double)decimal.MaxValue)
        {
            return false;
        }

        fee = (decimal)kohaFee.Value;
        return true;
    }

    /// <summary>
    /// The deposit is <c>no_issues_charge</c>, which Koha stores as a whole number (brief 030, rule 1). <c>null</c> or
    /// missing is no deposit. One that is negative, has a fraction, or is too large for an <see cref="int"/> is not valid.
    /// </summary>
    private static bool TryReadDeposit(double? kohaDeposit, out int? deposit)
    {
        deposit = null;
        if (kohaDeposit is not { } value)
        {
            return true;
        }

        if (value < 0 || value > int.MaxValue || Math.Floor(value) != value)
        {
            return false;
        }

        deposit = (int)value;
        return true;
    }

    /// <summary>
    /// The membership length is <c>enrolment_period</c> when that is a number without a fraction and above 0, and
    /// null otherwise (brief 004, part 3). A value too large for an <see cref="int"/> is not usable either.
    /// </summary>
    private static int? MembershipMonthsOf(double? enrolmentPeriod) =>
        enrolmentPeriod is { } period && period > 0 && period <= int.MaxValue && Math.Floor(period) == period
            ? (int)period
            : null;

    private ListGatewayResult<PatronCategory> Failed(KohaFailure failure, int? statusCode)
    {
        LogFailure(KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode);
        return ListGatewayResult<PatronCategory>.Failed(KohaFailureListOutcomeMapper.ToListOutcome(failure));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha listPatronCategories failed: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string errorCode, int? kohaStatus);
}
