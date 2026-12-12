using Minioasis.Api.Shared.Requests;
using Minioasis.Application.Patrons.Requests;
using System.Text.Json;

namespace Minioasis.Api.Patrons.Requests;

/// <summary>
/// Converts the route value and the body of <c>terminatePatron</c> into the request of the use case (brief 030, part
/// 3). It decides nothing about a value: Application checks the reason and that the amount owed is 0 or more with at
/// most two decimal places (CD-002).
/// </summary>
internal static class JsonTerminatePatronRequestMapper
{
    /// <summary>
    /// Reads the body. A content type that is not <c>application/json</c>, or a body that is not a JSON object, gives a
    /// request without a reason and an amount. A <c>reason</c> that is not a string, and an <c>owed</c> that is not a
    /// number or is too large for a decimal, are left out. Other properties are ignored.
    /// </summary>
    public static async Task<TerminatePatronRequest> ReadAsync(string patronId, HttpRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var malformed = new TerminatePatronRequest(patronId, Reason: null, Owed: null);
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

            var body = JsonRequestBody.ReadableProperties(document.RootElement);
            string? reason = null;
            if (body.TryGetValue("reason", out var reasonValue) && reasonValue.ValueKind == JsonValueKind.String)
            {
                try
                {
                    reason = reasonValue.GetString();
                }
                catch (InvalidOperationException)
                {
                    // A string with an unpaired surrogate escape is not text; Application refuses the missing reason.
                }
            }

            decimal? owed = body.TryGetValue("owed", out var owedValue)
                && owedValue.ValueKind == JsonValueKind.Number
                && owedValue.TryGetDecimal(out var amount)
                    ? amount
                    : null;
            return new TerminatePatronRequest(patronId, reason, owed);
        }
    }
}
