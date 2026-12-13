using Minioasis.Api.Shared.Requests;
using Minioasis.Application.History.Requests;
using System.Text.Json;

namespace Minioasis.Api.History.Requests;

/// <summary>
/// Converts the body of <c>searchHistory</c> into the request of the use case (brief 034, part 3). It decides nothing
/// about the values: Application checks the event, the dates, and the range of the page (CD-002).
/// </summary>
internal static class JsonSearchHistoryRequestMapper
{
    /// <summary>
    /// Reads the body. A content type that is not <c>application/json</c>, a body that is not a JSON object, an
    /// <c>event</c>, <c>from</c>, or <c>to</c> that is missing or neither a string nor <c>null</c>, and a <c>page</c> or
    /// <c>pageSize</c> that is missing or not a whole number that fits in a 32-bit signed integer give
    /// <see cref="SearchHistoryRequest.Malformed"/>. A string that cannot be read as text is not a string. Other
    /// properties are ignored, as in the other bodies of the API.
    /// </summary>
    public static async Task<SearchHistoryRequest> ReadAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!JsonRequestBody.IsJson(request.ContentType))
        {
            return SearchHistoryRequest.Malformed;
        }

        JsonDocument document;
        try
        {
            document = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken);
        }
        catch (JsonException)
        {
            return SearchHistoryRequest.Malformed;
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return SearchHistoryRequest.Malformed;
            }

            var properties = JsonRequestBody.ReadableProperties(document.RootElement);
            return TryText(properties, "event", out var chosen)
                && TryText(properties, "from", out var from)
                && TryText(properties, "to", out var to)
                && WholeNumber(properties, "page") is { } page
                && WholeNumber(properties, "pageSize") is { } pageSize
                    ? new SearchHistoryRequest(chosen, from, to, page, pageSize)
                    : SearchHistoryRequest.Malformed;
        }
    }

    /// <summary>A property that is present and is a string or <c>null</c>.</summary>
    private static bool TryText(Dictionary<string, JsonElement> properties, string name, out string? value)
    {
        value = null;
        if (!properties.TryGetValue(name, out var element))
        {
            return false;
        }

        if (element.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (element.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        try
        {
            value = element.GetString();
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private static int? WholeNumber(Dictionary<string, JsonElement> properties, string name) =>
        properties.TryGetValue(name, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt32(out var number)
            ? number
            : null;
}
