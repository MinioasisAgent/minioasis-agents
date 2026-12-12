using System.Text.Json;

namespace Minioasis.Api.Shared.Requests;

/// <summary>
/// Reads the body of a search for one page, which <c>searchPatrons</c> and <c>searchTitles</c> share: a JSON object
/// with <c>text</c>, <c>page</c>, <c>pageSize</c>, and the optional <c>advanced</c> (brief 016, part 3; brief 010,
/// part 3; brief 025, part 3). It decides nothing about the values: Application removes the white space, checks the
/// length of each text, the dates, the values of a list, and the range of the page number and the page size (CD-002).
/// </summary>
internal static class JsonSearchRequestBody
{
    /// <summary>
    /// Reads the body. A content type that is not <c>application/json</c>, by the rule of <c>addPatron</c>, a body that is
    /// not a JSON object, a <c>text</c> that is missing or not a string, and a <c>page</c> or <c>pageSize</c> that is
    /// missing or not a whole number that fits in a 32-bit signed integer give <c>null</c>. A string that cannot be read
    /// as text, because it holds an unpaired surrogate escape or bytes that are not valid UTF-8, is not a string either.
    /// Other properties are ignored, as in the bodies of brief 003. When <paramref name="advancedNames"/> is given, the
    /// route has <c>advanced</c> (brief 025, part 3): missing or <c>null</c>, it gives no advanced search; otherwise it
    /// must be an object whose every property is one of <paramref name="advancedNames"/> and is a string or <c>null</c>,
    /// or the body gives <c>null</c>. When <paramref name="advancedNames"/> is <c>null</c>, <c>advanced</c> is ignored
    /// like any other property.
    /// </summary>
    public static async Task<SearchRequestBody?> ReadAsync(
        HttpRequest request,
        IReadOnlySet<string>? advancedNames,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!JsonRequestBody.IsJson(request.ContentType))
        {
            return null;
        }

        JsonDocument document;
        try
        {
            document = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken);
        }
        catch (JsonException)
        {
            return null;
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var properties = JsonRequestBody.ReadableProperties(document.RootElement);
            if (!properties.TryGetValue("text", out var text)
                || text.ValueKind != JsonValueKind.String
                || WholeNumber(properties, "page") is not { } page
                || WholeNumber(properties, "pageSize") is not { } pageSize)
            {
                return null;
            }

            try
            {
                return TryReadAdvanced(properties, advancedNames, out var advanced)
                    ? new SearchRequestBody(text.GetString()!, page, pageSize, advanced)
                    : null;
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }
    }

    /// <summary>
    /// Reads <c>advanced</c>: <paramref name="fields"/> holds its fields by name, <c>null</c> values included, or is
    /// <c>null</c> when <c>advanced</c> is missing or <c>null</c>. Returns <c>false</c> when <c>advanced</c> is neither
    /// an object nor <c>null</c>, a property is not one of <paramref name="names"/>, or a value is not a string or
    /// <c>null</c>. A name or a string that cannot be read as text throws <see cref="InvalidOperationException"/>, which
    /// the caller reads as a malformed body.
    /// </summary>
    private static bool TryReadAdvanced(
        Dictionary<string, JsonElement> properties,
        IReadOnlySet<string>? names,
        out IReadOnlyDictionary<string, string?>? fields)
    {
        fields = null;
        if (names is null || !properties.TryGetValue("advanced", out var advanced) || advanced.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (advanced.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var read = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var property in advanced.EnumerateObject())
        {
            if (!names.Contains(property.Name) || property.Value.ValueKind is not (JsonValueKind.String or JsonValueKind.Null))
            {
                return false;
            }

            read[property.Name] = property.Value.GetString();
        }

        fields = read;
        return true;
    }

    private static int? WholeNumber(Dictionary<string, JsonElement> properties, string name) =>
        properties.TryGetValue(name, out var value)
        && value.ValueKind == JsonValueKind.Number
        && value.TryGetInt32(out var number)
            ? number
            : null;
}
