using System.Text.Json;

namespace Minioasis.Koha.Members.Adapters;

/// <summary>
/// Reads the text of a Koha answer that is parsed by hand. The JSON reader accepts a string escape that holds an
/// unpaired surrogate, such as <c>"\ud800"</c>, but .NET cannot read it as text: <see cref="JsonElement.GetString"/>,
/// <see cref="JsonProperty.Name"/>, <see cref="JsonElement.ValueEquals(string)"/>, and
/// <see cref="JsonElement.TryGetProperty(string, out JsonElement)"/> then throw <see cref="InvalidOperationException"/>.
/// Reading through this class lets no such exception leave the reader: a value that cannot be read as text is not
/// text, and a property whose name cannot be read as text is not there.
/// </summary>
internal static class ReadableJson
{
    /// <summary>
    /// The properties of a JSON object whose names can be read as text. When a name occurs twice, the last one counts,
    /// as with <see cref="JsonElement.TryGetProperty(string, out JsonElement)"/>.
    /// </summary>
    public static IReadOnlyDictionary<string, JsonElement> Properties(JsonElement jsonObject)
    {
        var properties = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in jsonObject.EnumerateObject())
        {
            if (Name(property) is { } name)
            {
                properties[name] = property.Value;
            }
        }

        return properties;
    }

    /// <summary>The text of a JSON string, or <c>null</c> for any other value and for a string that cannot be read as text.</summary>
    public static string? Text(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String)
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

    /// <summary>The text of the named property of a JSON object, as <see cref="Text"/> reads it, or <c>null</c>.</summary>
    public static string? Text(IReadOnlyDictionary<string, JsonElement> properties, string name) =>
        properties.TryGetValue(name, out var value) ? Text(value) : null;

    private static string? Name(JsonProperty property)
    {
        try
        {
            return property.Name;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }
}
