using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Shared.Json;
using System.Text.Json;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Where each field of a title lives in Koha's MARC 21 record, in MARC-in-JSON: the record that <c>addBiblio</c> is
/// sent (brief 013, rule 7), and the fields that are read back from <c>getBiblio</c> (rule 8). Both directions use the
/// one table <see cref="Places"/>, so that a field is read from the place where it is written.
/// </summary>
internal static class KohaMarcTitleRecord
{
    /// <summary>The media type of MARC-in-JSON, which Koha's <c>addBiblio</c> and <c>getBiblio</c> accept.</summary>
    public const string MediaType = "application/marc-in-json";

    /// <summary>The leader of every record that Minioasis creates (rule 7).</summary>
    public const string Leader = "00000nam a22000007a 4500";

    /// <summary>The source of the classification in <c>084 $2</c>: the New Classification Scheme for Chinese Libraries.</summary>
    public const string ClassificationSource = "ncsclt";

    private const char Blank = ' ';

    /// <summary>The data fields of rule 7, in the order in which they are written.</summary>
    private static readonly FieldPlace[] Places =
    [
        new("020", Blank, Blank),
        new("041", Blank, Blank),
        new("084", Blank, Blank),
        new("100", '1', Blank),
        new("245", '1', '0'),
        new("264", Blank, '1'),
        new("653", Blank, Blank),
        new("942", Blank, Blank),
    ];

    /// <summary>
    /// The record of rule 7, as UTF-8 JSON. A field is written only when it has a value, and a subfield only when it
    /// has a value.
    /// </summary>
    public static byte[] Write(NewTitle title)
    {
        ArgumentNullException.ThrowIfNull(title);

        var subfields = new Dictionary<string, (char Code, string? Value)[]>
        {
            ["020"] = [('a', title.Isbn), ('q', title.Binding)],
            ["041"] = [('a', title.LanguageId)],
            ["084"] = [('a', title.ClassMark), ('2', title.ClassMark is null ? null : ClassificationSource)],
            ["100"] = [('a', title.Author)],
            ["245"] = [('a', title.Title)],
            ["264"] = [('b', title.Publisher)],
            ["653"] = [('a', title.Subject)],
            ["942"] = [('c', title.MaterialTypeId)],
        };

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("leader", Leader);
            writer.WriteStartArray("fields");
            foreach (var place in Places)
            {
                var values = subfields[place.Tag].Where(subfield => subfield.Value is not null).ToArray();
                if (values.Length == 0)
                {
                    continue;
                }

                writer.WriteStartObject();
                writer.WriteStartObject(place.Tag);
                writer.WriteString("ind1", place.Indicator1.ToString());
                writer.WriteString("ind2", place.Indicator2.ToString());
                writer.WriteStartArray("subfields");
                foreach (var (code, value) in values)
                {
                    writer.WriteStartObject();
                    writer.WriteString(code.ToString(), value);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return stream.ToArray();
    }

    /// <summary>
    /// The fields of rule 8: each is the value of the first subfield with its code in a field with its tag, in the
    /// order of the record, or null when the record has none or it is empty. Returns null when the record is not
    /// MARC-in-JSON, or when one of these fields or subfields does not have the shape that MARC-in-JSON gives it.
    /// </summary>
    public static StoredTitle? Read(JsonElement record)
    {
        if (record.ValueKind != JsonValueKind.Object
            || !ReadableJson.Properties(record).TryGetValue("fields", out var fields)
            || fields.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var found = new Dictionary<(string Tag, string Code), string>();
        foreach (var field in fields.EnumerateArray())
        {
            if (field.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            foreach (var (tag, content) in ReadableJson.Properties(field))
            {
                if (Places.Any(place => place.Tag == tag) && !TryCollect(tag, content, found))
                {
                    return null;
                }
            }
        }

        string? Value(string tag, char code) =>
            found.TryGetValue((tag, code.ToString()), out var value) && value.Length > 0 ? value : null;

        return new StoredTitle
        {
            Isbn = Value("020", 'a'),
            Binding = Value("020", 'q'),
            LanguageId = Value("041", 'a'),
            ClassMark = Value("084", 'a'),
            Author = Value("100", 'a'),
            Title = Value("245", 'a'),
            Publisher = Value("264", 'b'),
            Subject = Value("653", 'a'),
            MaterialTypeId = Value("942", 'c'),
        };
    }

    /// <summary>
    /// Records the subfields of one data field whose code has no value yet. A data field is an object with an array
    /// <c>subfields</c> of objects, each of which holds one code with a string.
    /// </summary>
    private static bool TryCollect(string tag, JsonElement content, Dictionary<(string Tag, string Code), string> found)
    {
        if (content.ValueKind != JsonValueKind.Object
            || !ReadableJson.Properties(content).TryGetValue("subfields", out var subfields)
            || subfields.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (var subfield in subfields.EnumerateArray())
        {
            if (subfield.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            foreach (var (code, value) in ReadableJson.Properties(subfield))
            {
                if (ReadableJson.Text(value) is not { } text)
                {
                    return false;
                }

                found.TryAdd((tag, code), text);
            }
        }

        return true;
    }

    private sealed record FieldPlace(string Tag, char Indicator1, char Indicator2);
}
