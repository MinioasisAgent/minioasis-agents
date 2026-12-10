using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Patrons.Abstractions;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Results;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Generated.AuthorisedValues;
using Minioasis.Koha.Generated.AuthorisedValues.Contracts;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;

namespace Minioasis.Koha.Patrons.Adapters;

/// <summary>
/// Reads the values of Koha's authorised value category <c>Bsort1</c>, which are the patrons' groups
/// (<c>listAuthorisedValues</c>), and translates Koha's answer into an outcome (brief 003, part 3; ER-010).
/// </summary>
internal sealed partial class KohaListPatronGroupsAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaListPatronGroupsAdapter> logger) : IListPatronGroupsGateway
{
    /// <summary>The authorised value category whose values are the groups (brief 003, part 4).</summary>
    private const string GroupCategory = "Bsort1";

    /// <summary>Koha's page size that returns every entry (brief 003, part 4).</summary>
    private const int EveryEntry = -1;

    public async Task<ListGatewayResult<GroupValue>> ListPatronGroupsAsync(CancellationToken cancellationToken)
    {
        var client = new GeneratedKohaAuthorisedValueClient(httpClientFactory.CreateClient(KohaClientNames.Api))
        {
            BaseUrl = options.Value.ApiBaseAddress.AbsoluteUri,
        };

        try
        {
            var values = await client.ListAuthorisedValuesAsync(
                GroupCategory,
                authorised_value_id: null,
                category_name: null,
                value: null,
                description: null,
                opac_description: null,
                image_url: null,
                _match: null,
                _order_by: null,
                _page: null,
                _per_page: EveryEntry,
                q: null,
                cancellationToken);
            return ToResult(values);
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

    private ListGatewayResult<GroupValue> ToResult(IEnumerable<Authorised_value?> values)
    {
        var entries = new List<GroupValue>();
        foreach (var value in values)
        {
            if (value is null || string.IsNullOrEmpty(value.Value))
            {
                return Failed(KohaFailure.InvalidResponse, statusCode: 200);
            }

            entries.Add(new GroupValue(value.Value, value.Description));
        }

        return ListGatewayResult<GroupValue>.Listed(entries);
    }

    private ListGatewayResult<GroupValue> Failed(KohaFailure failure, int? statusCode)
    {
        LogFailure(KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode);
        return ListGatewayResult<GroupValue>.Failed(KohaFailureListOutcomeMapper.ToListOutcome(failure));
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha listAuthorisedValues failed: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string errorCode, int? kohaStatus);
}
