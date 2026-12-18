using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Titles.Abstractions;
using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Generated.AuthorisedValues;
using Minioasis.Koha.Generated.AuthorisedValues.Contracts;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Reads the values of Koha's authorised value category <c>LANG</c>, which are the languages
/// (<c>listAuthorisedValues</c>), and translates Koha's answer (brief 013, part 3; ER-010).
/// </summary>
internal sealed class KohaListLanguagesAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaListLanguagesAdapter> logger) : IListLanguagesGateway
{
    private const string Operation = "listAuthorisedValues of LANG";

    /// <summary>The authorised value category whose values are the languages (brief 013, part 4).</summary>
    private const string LanguageCategory = "LANG";

    /// <summary>Koha's page size that returns every entry; Koha otherwise returns 20 (brief 013, part 3).</summary>
    private const int EveryEntry = -1;

    public async Task<IReadOnlyList<CatalogueValue>> ListLanguagesAsync(CancellationToken cancellationToken)
    {
        var client = new GeneratedKohaAuthorisedValueClient(httpClientFactory.CreateClient(KohaClientNames.Api))
        {
            BaseUrl = options.Value.ApiBaseAddress.AbsoluteUri,
        };

        try
        {
            var values = await client.ListAuthorisedValuesAsync(
                LanguageCategory,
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
            throw KohaFailures.Status(logger, Operation, exception.StatusCode);
        }
    }

    private List<CatalogueValue> ToResult(IEnumerable<Authorised_value?> values)
    {
        var entries = new List<CatalogueValue>();
        foreach (var value in values)
        {
            if (value is null || string.IsNullOrEmpty(value.Value))
            {
                throw KohaFailures.InvalidAnswer(logger, Operation, 200);
            }

            entries.Add(new CatalogueValue(value.Value, value.Description));
        }

        return entries;
    }
}
