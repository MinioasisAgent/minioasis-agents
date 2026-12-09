using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Results;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Shared.Failures;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Json;
using Minioasis.Koha.Shared.Options;
using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Members.Adapters;

/// <summary>
/// Reads a patron's category and library (<c>getPatron</c>) and changes the patron (<c>updatePatron</c>), and
/// translates Koha's answers (brief 009, part 3; ER-010). The change is sent one time and is never repeated (EX-010).
/// </summary>
/// <remarks>
/// The requests are built here and not by the generated client. The generated <c>updatePatron</c> writes its body with
/// the serializer settings of the add, which leave out every property that is <c>null</c>; rule 5 needs each empty
/// optional field sent as <c>null</c>, so that Koha clears it. The generated <c>getPatron</c> would read the whole answer
/// into the generated <c>Patron</c> type, where only two fields are needed. The paths, methods, and fields come from
/// <c>getPatron</c> and <c>updatePatron</c> in <c>contracts/patrons.openapi.json</c> (EX-001). No log line holds a field
/// of the member or Koha's error text, which can repeat the IC (brief 003, part 3, "Logging").
/// </remarks>
internal sealed partial class KohaUpdateMemberAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaUpdateMemberAdapter> logger) : IUpdateMemberGateway
{
    private const string GetPatron = "getPatron";
    private const string UpdatePatron = "updatePatron";
    private const string IcNotUnique = "attribute_not_unique";
    private const string NotFound = "not_found";

    public async Task<StoredMemberGatewayResult> ReadMemberAsync(MemberId memberId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(memberId);

        using var request = new HttpRequestMessage(HttpMethod.Get, PatronUri(memberId));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
            switch (status)
            {
                case 200:
                    return ReadStoredMember(answer, memberId) is { } member
                        ? StoredMemberGatewayResult.Found(member)
                        : ReadFailed(KohaFailure.InvalidResponse, status);
                case 404 when ErrorCode(answer) == NotFound:
                    return StoredMemberGatewayResult.Failed(GetMemberOutcome.NotFound);
                default:
                    return ReadFailed(KohaStatusFailureMapper.ToFailure(status), status);
            }
        }
        catch (KohaAuthenticationException)
        {
            return ReadFailed(KohaFailure.AuthenticationFailed, statusCode: null);
        }
        catch (HttpRequestException)
        {
            return ReadFailed(KohaFailure.Unavailable, statusCode: null);
        }
        catch (TimeoutException)
        {
            return ReadFailed(KohaFailure.Unavailable, statusCode: null);
        }
    }

    public async Task<UpdateMemberOutcome> UpdateMemberAsync(
        MemberId memberId,
        NewMember member,
        string libraryCode,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(memberId);
        ArgumentNullException.ThrowIfNull(member);
        ArgumentException.ThrowIfNullOrEmpty(libraryCode);

        using var request = new HttpRequestMessage(HttpMethod.Put, PatronUri(memberId))
        {
            Content = new StringContent(ToPatron(member, libraryCode).ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        try
        {
            using var response = await httpClientFactory.CreateClient(KohaClientNames.Api).SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            if (status is 200 or 204)
            {
                // Only the status counts: Koha has saved the change whatever its body holds.
                return UpdateMemberOutcome.Updated;
            }

            using var answer = await KohaJsonBody.ReadAsync(response, cancellationToken);
            var errorCode = ErrorCode(answer);
            return (status, errorCode) switch
            {
                (400, IcNotUnique) => UpdateMemberOutcome.IcAlreadyRegistered,
                (404, NotFound) => UpdateMemberOutcome.NotFound,
                _ => UpdateFailed(KohaStatusFailureMapper.ToFailure(status), status, KohaErrorCodeLogFilter.Filter(errorCode)),
            };
        }
        catch (KohaAuthenticationException)
        {
            return UpdateFailed(KohaFailure.AuthenticationFailed, statusCode: null, errorCode: null);
        }
        catch (HttpRequestException)
        {
            return UpdateFailed(KohaFailure.Unavailable, statusCode: null, errorCode: null);
        }
        catch (TimeoutException)
        {
            return UpdateFailed(KohaFailure.Unavailable, statusCode: null, errorCode: null);
        }
    }

    /// <summary>
    /// The body of rule 5, and no other field: the mapping of brief 003, part 3, without <c>userid</c>, with each absent
    /// optional field as <c>null</c>; <c>preferred_name</c> as the first name; the IC as the one extended attribute; and
    /// the patron's current library. Koha therefore keeps the card number and <c>userid</c>.
    /// </summary>
    private static JsonObject ToPatron(NewMember member, string libraryCode) => new()
    {
        ["firstname"] = member.FirstName,
        ["surname"] = member.LastName,
        ["other_name"] = member.ChineseName,
        ["date_enrolled"] = Date(member.DateEnrolled),
        ["expiry_date"] = Date(member.ExpiryDate),
        ["category_id"] = member.MemberTypeId,
        ["statistics_1"] = member.GroupId,
        ["gender"] = member.Gender == MemberGender.Male ? "M" : "F",
        ["extended_attributes"] = new JsonArray(new JsonObject
        {
            ["type"] = KohaPatronAttributeTypes.Ic,
            ["value"] = member.Ic,
        }),
        ["phone"] = member.Mobile,
        ["email"] = member.Email,
        ["address"] = member.AddressLine1,
        ["address2"] = member.AddressLine2,
        ["city"] = member.City,
        ["state"] = member.State,
        ["postal_code"] = member.Postcode,
        ["country"] = member.Country,
        ["staff_notes"] = member.Note,
        ["preferred_name"] = member.FirstName,
        ["library_id"] = libraryCode,
    };

    private static string Date(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private Uri PatronUri(MemberId memberId) => new(options.Value.ApiBaseAddress, $"patrons/{memberId}");

    /// <summary>
    /// A JSON object whose <c>patron_id</c> is the requested number, with <c>category_id</c> and <c>library_id</c> as
    /// strings that are not empty, is the patron. Any other answer is an invalid response: without the category, rule 4
    /// cannot be checked, and without the library, the change cannot keep it.
    /// </summary>
    private static StoredMember? ReadStoredMember(JsonDocument? answer, MemberId memberId)
    {
        if (answer?.RootElement is not { ValueKind: JsonValueKind.Object } patron)
        {
            return null;
        }

        var properties = ReadableJson.Properties(patron);
        return properties.TryGetValue("patron_id", out var patronId)
            && patronId.ValueKind == JsonValueKind.Number
            && patronId.TryGetInt32(out var number)
            && number == memberId.Value
            && ReadableJson.Text(properties, "category_id") is { Length: > 0 } categoryCode
            && ReadableJson.Text(properties, "library_id") is { Length: > 0 } libraryCode
                ? new StoredMember(categoryCode, libraryCode)
                : null;
    }

    /// <summary>The <c>error_code</c> of an error answer, or <c>null</c> when it has none that can be read.</summary>
    private static string? ErrorCode(JsonDocument? answer) =>
        answer?.RootElement is { ValueKind: JsonValueKind.Object } root
            ? ReadableJson.Text(ReadableJson.Properties(root), "error_code")
            : null;

    private StoredMemberGatewayResult ReadFailed(KohaFailure failure, int? statusCode)
    {
        LogFailure(GetPatron, KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode, kohaErrorCode: null);
        return StoredMemberGatewayResult.Failed(failure switch
        {
            KohaFailure.AuthenticationFailed => GetMemberOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => GetMemberOutcome.Unavailable,
            _ => GetMemberOutcome.InvalidResponse,
        });
    }

    private UpdateMemberOutcome UpdateFailed(KohaFailure failure, int? statusCode, string? errorCode)
    {
        LogFailure(UpdatePatron, KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode, errorCode);
        return failure switch
        {
            KohaFailure.AuthenticationFailed => UpdateMemberOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => UpdateMemberOutcome.Unavailable,
            _ => UpdateMemberOutcome.InvalidResponse,
        };
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Koha {KohaOperation} failed in members.update: {ErrorCode}, Koha status {KohaStatus}, Koha error_code {KohaErrorCode}.")]
    private partial void LogFailure(string kohaOperation, string errorCode, int? kohaStatus, string? kohaErrorCode);
}
