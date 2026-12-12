using Minioasis.Api.Shared.Requests;
using Minioasis.Application.Memberships.Requests;
using System.Text.Json;

namespace Minioasis.Api.Memberships.Requests;

/// <summary>
/// Converts the route value and the body of <c>upgradeMembership</c> and <c>renewMembership</c> into the request of the
/// use case (brief 029, part 3, the schema <c>MembershipChange</c>). It decides nothing about the values: Application
/// checks them (CD-002).
/// </summary>
internal static class JsonChangeMembershipRequestMapper
{
    /// <summary>
    /// Reads the body. A content type that is not <c>application/json</c> or a body that is not a JSON object gives a
    /// request without values. A <c>patronTypeId</c> or <c>expiryDate</c> that is not a string, and an <c>amount</c> that
    /// is not a number or is too large for a decimal, is passed on as missing. Other properties are ignored, as in the
    /// bodies of brief 003.
    /// </summary>
    public static async Task<ChangeMembershipRequest> ReadAsync(string patronId, HttpRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var malformed = new ChangeMembershipRequest(patronId, PatronTypeId: null, Amount: null, ExpiryDate: null);
        if (!JsonRequestBody.IsJson(request.ContentType))
        {
            return malformed;
        }

        JsonDocument document;
        try
        {
            document = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken);
        }
        catch (JsonException)
        {
            return malformed;
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return malformed;
            }

            var properties = JsonRequestBody.ReadableProperties(document.RootElement);
            return new ChangeMembershipRequest(
                patronId,
                Text(properties, "patronTypeId"),
                properties.TryGetValue("amount", out var amount)
                    && amount.ValueKind == JsonValueKind.Number
                    && amount.TryGetDecimal(out var value)
                        ? value
                        : null,
                Text(properties, "expiryDate"));
        }
    }

    /// <summary>The text of a string property, or <c>null</c> when it is missing, not a string, or cannot be read as text.</summary>
    private static string? Text(Dictionary<string, JsonElement> properties, string name)
    {
        if (!properties.TryGetValue(name, out var value) || value.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        try
        {
            return value.GetString();
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }
}
