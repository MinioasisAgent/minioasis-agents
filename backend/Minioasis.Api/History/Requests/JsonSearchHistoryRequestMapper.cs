using Minioasis.Api.Shared.Requests;
using Minioasis.Application.History.Requests;
using System.Text.Json;

namespace Minioasis.Api.History.Requests;

/// <summary>
/// Converts the body of <c>searchHistory</c> into the request of the use case (brief 034, part 3, and brief 035, part 3).
/// It decides nothing about the values: Application checks the events, the order, the dates, and the range of the page
/// (CD-002).
/// </summary>
internal static class JsonSearchHistoryRequestMapper
{
    /// <summary>
    /// Reads the body. A content type that is not <c>application/json</c>, a body that is not a JSON object, an
    /// <c>events</c> that is missing or not an array of strings, an <c>order</c> that is missing or not a string, a
    /// <c>from</c> or <c>to</c> that is missing or neither a string nor <c>null</c>, and a <c>page</c> or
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
            return Texts(properties, "events") is { } events
                && TryText(properties, "order", out var order) && order is not null
                && TryText(properties, "from", out var from)
                && TryText(properties, "to", out var to)
                && WholeNumber(properties, "page") is { } page
                && WholeNumber(properties, "pageSize") is { } pageSize
                    ? new SearchHistoryRequest(events, order, from, to, page, pageSize)
                    : SearchHistoryRequest.Malformed;
        }
    }

    /// <summary>A property that is present and is an array of strings, as their list in order; otherwise <c>null</c>.</summary>
    private static List<string>? Texts(Dictionary<string, JsonElement> properties, string name)
    {
        if (!properties.TryGetValue(name, out var array) || array.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var texts = new List<string>();
        foreach (var element in array.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.String || !TryString(element, out var text))
            {
                return null;
            }

            texts.Add(text);
        }

        return texts;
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

        if (element.ValueKind != JsonValueKind.String || !TryString(element, out var text))
        {
            return false;
        }

        value = text;
        return true;
    }

    /// <summary>A JSON string that can be read as text.</summary>
    private static bool TryString(JsonElement element, out string text)
    {
        try
        {
            text = element.GetString()!;
            return true;
        }
        catch (InvalidOperationException)
        {
            text = string.Empty;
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
