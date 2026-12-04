using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Minioasis.Application.Members.Abstractions;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Responses;
using Minioasis.Application.Members.Results;
using Minioasis.Koha.Authentication.Exceptions;
using Minioasis.Koha.Shared.Http;
using Minioasis.Koha.Shared.Options;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Koha.Members.Adapters;

/// <summary>
/// Reads one patron with its extended attributes from Koha (<c>getPatron</c>), and translates Koha's answer into an
/// outcome (brief 003, part 3; ER-010).
/// </summary>
/// <remarks>
/// The request is built here and not by the generated client, for two reasons. The generated method cannot send
/// <c>x-koha-embed</c>, which <c>backend/nswag.json</c> excludes because NSwag 14.7.1 generates code for it that does
/// not compile (brief 003, part 7). And the generated method reads the whole answer into the generated <c>Patron</c>
/// type, so a field whose JSON type differs from Koha's contract would fail the whole read; brief 003, part 3, instead
/// passes each field on when it is a string that is not empty and as <c>null</c> otherwise, so that a record that
/// lacks a field is still shown. The path, the method, and the header come from <c>getPatron</c> in
/// <c>contracts/patrons.openapi.json</c> (EX-001), and only the fields that part 3 names are read from the answer.
/// </remarks>
internal sealed partial class KohaGetMemberAdapter(
    IHttpClientFactory httpClientFactory,
    IOptions<KohaOptions> options,
    ILogger<KohaGetMemberAdapter> logger) : IGetMemberGateway
{
    private const string EmbedHeader = "x-koha-embed";
    private const string ExtendedAttributes = "extended_attributes";

    public async Task<GetMemberGatewayResult> GetMemberAsync(MemberId memberId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(memberId);

        var client = httpClientFactory.CreateClient(KohaClientNames.Api);
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            new Uri(options.Value.ApiBaseAddress, $"patrons/{memberId}"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add(EmbedHeader, ExtendedAttributes);

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            if (status == 200)
            {
                using var patron = await ReadJsonAsync(response, cancellationToken);
                return ToResult(patron, memberId);
            }

            if (status == 404)
            {
                using var error = await ReadJsonAsync(response, cancellationToken);
                if (IsNotFound(error))
                {
                    return GetMemberGatewayResult.Failed(GetMemberOutcome.NotFound);
                }
            }

            return Failed(KohaStatusFailureMapper.ToFailure(status), status);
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

    /// <summary>
    /// The body as JSON, or <c>null</c> when it is not JSON. The deadline handler has already buffered it. The bytes
    /// are parsed as they are, and not decoded to text first, so that bytes which are not valid UTF-8 make the read of
    /// that string fail instead of turning into replacement characters that staff would see as the member's data.
    /// </summary>
    private static async Task<JsonDocument?> ReadJsonAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        try
        {
            return await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Whether the <c>error_code</c> of a 404 is <c>not_found</c>. When the search for <c>error_code</c> meets a property
    /// name that cannot be read, it is not, and the 404 is an invalid response.
    /// </summary>
    private static bool IsNotFound(JsonDocument? error)
    {
        try
        {
            return error?.RootElement is { ValueKind: JsonValueKind.Object } root
                && root.TryGetProperty("error_code", out var code)
                && code.ValueKind == JsonValueKind.String
                && code.ValueEquals("not_found");
        }
        catch (InvalidOperationException)
        {
            // System.Text.Json throws InvalidOperationException when a property name or a string value holds an
            // unpaired surrogate escape such as \ud800, or bytes that are not valid UTF-8.
            return false;
        }
    }

    /// <summary>
    /// A JSON object whose <c>patron_id</c> is the requested number is the member. Each field is passed on when it is
    /// a string that is not empty, and is <c>null</c> otherwise, so that a record that lacks a field is still shown.
    /// When a property name or a string value that this read meets cannot be read, the answer is an invalid response,
    /// and not a field that is <c>null</c>: <c>null</c> would show staff a dash for text that Koha holds.
    /// </summary>
    private GetMemberGatewayResult ToResult(JsonDocument? document, MemberId memberId) =>
        ReadMember(document, memberId) is { } member
            ? GetMemberGatewayResult.Found(member)
            : Failed(KohaFailure.InvalidResponse, statusCode: 200);

    private static GetMemberResponse? ReadMember(JsonDocument? document, MemberId memberId)
    {
        try
        {
            return document?.RootElement is { ValueKind: JsonValueKind.Object } patron
                && patron.TryGetProperty("patron_id", out var patronId)
                && patronId.ValueKind == JsonValueKind.Number
                && patronId.TryGetInt32(out var number)
                && number == memberId.Value
                    ? ToMember(patron, memberId)
                    : null;
        }
        catch (InvalidOperationException)
        {
            // System.Text.Json throws InvalidOperationException when a property name or a string
            // value holds an unpaired surrogate escape such as \ud800, or bytes that are not valid UTF-8. The catch
            // covers only the reads of the parsed answer.
            return null;
        }
    }

    private static GetMemberResponse ToMember(JsonElement patron, MemberId memberId) =>
        new(
            memberId.ToString(),
            CardNumber: Text(patron, "cardnumber"),
            FirstName: Text(patron, "firstname"),
            LastName: Text(patron, "surname"),
            ChineseName: Text(patron, "other_name"),
            DateEnrolled: Text(patron, "date_enrolled"),
            ExpiryDate: Text(patron, "expiry_date"),
            MemberTypeId: Text(patron, "category_id"),
            GroupId: Text(patron, "statistics_1"),
            Gender: Gender(Text(patron, "gender")),
            Ic: Ic(patron),
            Mobile: Text(patron, "phone"),
            Email: Text(patron, "email"),
            AddressLine1: Text(patron, "address"),
            AddressLine2: Text(patron, "address2"),
            City: Text(patron, "city"),
            State: Text(patron, "state"),
            Postcode: Text(patron, "postal_code"),
            Country: Text(patron, "country"),
            Note: Text(patron, "staff_notes"));

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
        && value.GetString() is { Length: > 0 } text
            ? text
            : null;

    private static MemberGender? Gender(string? kohaGender) => kohaGender switch
    {
        "M" => MemberGender.Male,
        "F" => MemberGender.Female,
        _ => null,
    };

    /// <summary>The value of the first extended attribute of the type <c>IC</c>, or <c>null</c>.</summary>
    private static string? Ic(JsonElement patron)
    {
        if (!patron.TryGetProperty(ExtendedAttributes, out var attributes) || attributes.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var attribute in attributes.EnumerateArray())
        {
            if (attribute.ValueKind == JsonValueKind.Object && Text(attribute, "type") == KohaPatronAttributeTypes.Ic)
            {
                return Text(attribute, "value");
            }
        }

        return null;
    }

    private GetMemberGatewayResult Failed(KohaFailure failure, int? statusCode)
    {
        LogFailure(KohaFailureErrorDefinitionMapper.ToErrorDefinition(failure).Code, statusCode);
        return GetMemberGatewayResult.Failed(failure switch
        {
            KohaFailure.AuthenticationFailed => GetMemberOutcome.AuthenticationFailed,
            KohaFailure.Unavailable => GetMemberOutcome.Unavailable,
            _ => GetMemberOutcome.InvalidResponse,
        });
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Koha getPatron failed in members.get: {ErrorCode}, Koha status {KohaStatus}.")]
    private partial void LogFailure(string errorCode, int? kohaStatus);
}
