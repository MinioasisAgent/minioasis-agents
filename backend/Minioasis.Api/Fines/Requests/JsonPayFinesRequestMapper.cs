using Minioasis.Api.Shared.Requests;
using Minioasis.Application.Fines.Requests;
using System.Text.Json;

namespace Minioasis.Api.Fines.Requests;

/// <summary>
/// Converts the route value and the body of <c>payFines</c> into the request of the use case (brief 022, part 3). It
/// decides nothing about the amount: Application checks that it is above 0 with at most two decimal places (CD-002).
/// </summary>
internal static class JsonPayFinesRequestMapper
{
    /// <summary>
    /// Reads the body. A content type that is not <c>application/json</c>, a body that is not a JSON object, and an
    /// <c>amount</c> that is missing, not a number, or too large for a decimal give a request without an amount. Other
    /// properties are ignored, as in the bodies of brief 003.
    /// </summary>
    public static async Task<PayFinesRequest> ReadAsync(string patronId, HttpRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var malformed = new PayFinesRequest(patronId, Amount: null);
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
            return document.RootElement.ValueKind == JsonValueKind.Object
                && JsonRequestBody.ReadableProperties(document.RootElement).TryGetValue("amount", out var amount)
                && amount.ValueKind == JsonValueKind.Number
                && amount.TryGetDecimal(out var value)
                    ? new PayFinesRequest(patronId, value)
                    : malformed;
        }
    }
}
