using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Fines.Abstractions;
using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Outcomes;
using Minioasis.Application.Fines.Results;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Koha.Fines.Adapters;

/// <summary>
/// Reads the fine rules of a patron category, the system preference <c>FinesIncludeGracePeriod</c>, and the
/// library's closed days from Koha, for the estimate of brief 022, part 3, rule 7, and translates Koha's answers into
/// outcomes (ER-010).
/// </summary>
/// <remarks>
/// The paths and parameters come from <c>listCirculationRules</c> in <c>contracts/circulation_rules.openapi.json</c>,
/// <c>listSysprefs</c> in <c>contracts/sysprefs.openapi.json</c>, and <c>listLibraryClosedDates</c> in
/// <c>contracts/libraries.openapi.json</c> (EX-001). They are built here, because Koha writes the rule values as
/// strings that may be empty, and <c>listSysprefs</c> filters by "contains", so the row with exactly the name is taken.
/// </remarks>
internal sealed partial class KohaFineEstimateAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaFineEstimateAdapter> logger) : IFineEstimateGateway
{
    private const string GracePreference = "FinesIncludeGracePeriod";

    public async Task<FinesGatewayResult<OverdueFineRules>> ReadFineRulesAsync(
        string categoryCode,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(categoryCode);

        return await ReadAsync(
            "listCirculationRules",
            $"circulation_rules?effective=true&patron_category_id={Uri.EscapeDataString(categoryCode)}&library_id=*&item_type_id=*" +
            "&rules=fine,firstremind,chargeperiod,chargeperiod_charge_at,overduefinescap,cap_fine_to_replacement_price",
            ReadRules,
            cancellationToken);
    }

    public async Task<FinesGatewayResult<bool>> ReadFinesIncludeGracePeriodAsync(CancellationToken cancellationToken)
    {
        var value = await ReadAsync("listSysprefs", $"sysprefs?variable={GracePreference}", ReadPreference, cancellationToken);

        // Koha reads a preference as Perl does: on unless it is empty or "0".
        return value.IsRead
            ? FinesGatewayResult<bool>.Read(value.Value is not ("" or "0"))
            : FinesGatewayResult<bool>.Failed(value.Outcome);
    }

    public async Task<FinesGatewayResult<IReadOnlySet<DateOnly>>> ListClosedDaysAsync(
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken)
    {
        var library = Uri.EscapeDataString(options.Value.LibraryId!);
        var days = await ReadAsync(
            "listLibraryClosedDates",
            string.Create(CultureInfo.InvariantCulture, $"libraries/{library}/closed_dates?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"),
            ReadDays,
            cancellationToken);
        return days.IsRead
            ? FinesGatewayResult<IReadOnlySet<DateOnly>>.Read(days.Value)
            : FinesGatewayResult<IReadOnlySet<DateOnly>>.Failed(days.Outcome);
    }

    private async Task<FinesGatewayResult<T>> ReadAsync<T>(
        string operation,
        string pathAndQuery,
        Func<JsonElement, T?> read,
        CancellationToken cancellationToken)
        where T : class
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(options.Value.ApiBaseAddress, pathAndQuery));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            if (status != 200)
            {
                return Failed<T>(operation, KohaStatusFailureMapper.ToFailure(status), status);
            }

            using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
            return answer is not null && read(answer.RootElement) is { } value
                ? FinesGatewayResult<T>.Read(value)
                : Failed<T>(operation, KohaFailure.InvalidResponse, status);
        }
        catch (KohaAuthenticationException)
        {
            return Failed<T>(operation, KohaFailure.AuthenticationFailed, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return Failed<T>(operation, KohaFailure.Unavailable, statusCode: null);
        }
        catch (TimeoutException)
        {
            return Failed<T>(operation, KohaFailure.Unavailable, statusCode: null);
        }
    }

    /// <summary>
    /// The one effective rule set. An empty or missing value is Koha's "not set": 0 for the fine, the grace period,
    /// and the cap, no charge period, and no limit at the copy's price. A value that is not a number, or a grace period or charge period that is not
    /// a whole number, is an invalid response (<c>null</c>).
    /// </summary>
    private static OverdueFineRules? ReadRules(JsonElement answer)
    {
        if (answer.ValueKind != JsonValueKind.Array || answer.GetArrayLength() != 1
            || KohaAccountJson.Object(answer[0]) is not { } rules)
        {
            return null;
        }

        return TryNumber(rules, "fine", out var fine)
            && TryNumber(rules, "firstremind", out var grace) && IsWholeNumber(grace)
            && TryNumber(rules, "chargeperiod", out var chargePeriod) && IsWholeNumber(chargePeriod)
            && TryNumber(rules, "overduefinescap", out var cap)
                ? new OverdueFineRules(
                    fine ?? 0,
                    (int)(grace ?? 0),
                    (int?)chargePeriod,
                    Text(rules, "chargeperiod_charge_at") == "1",
                    cap ?? 0,
                    IsOn(Text(rules, "cap_fine_to_replacement_price")))
                : null;
    }

    /// <summary>
    /// A rule that is on or off, read as Koha's <c>CalcFine</c> reads it, as Perl does: on unless it is missing, empty,
    /// or "0" (brief 031, rule 6). The test Koha writes it as the string "1" (26.11, 2026-12-13).
    /// </summary>
    private static bool IsOn(string? value) => value is not (null or "" or "0");

    /// <summary>
    /// Reads a rule value as a number: <c>null</c> when it is empty or missing, false when it is not a number.
    /// </summary>
    private static bool TryNumber(IReadOnlyDictionary<string, JsonElement> rules, string name, out decimal? value)
    {
        value = null;
        var text = Text(rules, name);
        if (string.IsNullOrEmpty(text))
        {
            return true;
        }

        var styles = NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign;
        if (!decimal.TryParse(text, styles, CultureInfo.InvariantCulture, out var number))
        {
            return false;
        }

        value = number;
        return true;
    }

    private static bool IsWholeNumber(decimal? value) =>
        value is not { } number || (number == decimal.Truncate(number) && number is >= int.MinValue and <= int.MaxValue);

    /// <summary>A rule value as Koha writes it, a string or a number, or <c>null</c> when it is missing or <c>null</c>.</summary>
    private static string? Text(IReadOnlyDictionary<string, JsonElement> rules, string name) =>
        rules.TryGetValue(name, out var value) && value.ValueKind == JsonValueKind.Number
            ? value.GetRawText()
            : ReadableJson.Text(rules, name);

    /// <summary>The value of the row whose name is exactly the preference, or <c>null</c> when there is none.</summary>
    private static string? ReadPreference(JsonElement answer)
    {
        if (answer.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var element in answer.EnumerateArray())
        {
            if (KohaAccountJson.Object(element) is { } row && ReadableJson.Text(row, "variable") == GracePreference)
            {
                return ReadableJson.Text(row, "value") ?? string.Empty;
            }
        }

        return null;
    }

    /// <summary>A JSON array of dates as <c>YYYY-MM-DD</c>; anything else is an invalid response (<c>null</c>).</summary>
    private static HashSet<DateOnly>? ReadDays(JsonElement answer)
    {
        if (answer.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var days = new HashSet<DateOnly>();
        foreach (var element in answer.EnumerateArray())
        {
            if (!DateOnly.TryParseExact(ReadableJson.Text(element), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day))
            {
                return null;
            }

            days.Add(day);
        }

        return days;
    }

    private FinesGatewayResult<T> Failed<T>(string operation, KohaFailure failure, int? statusCode)
        where T : class
    {
        LogFailure(operation, KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode);
        return FinesGatewayResult<T>.Failed(failure switch
        {
            KohaFailure.AuthenticationFailed => FinesGatewayOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => FinesGatewayOutcome.Unavailable,
            _ => FinesGatewayOutcome.InvalidResponse,
        });
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha {KohaOperation} failed in fines.get: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string kohaOperation, string errorCode, int? kohaStatus);
}
