using Minioasis.Application.Titles.Models;
using Minioasis.Koha.Shared.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Minioasis.Koha.Titles.Adapters;

/// <summary>
/// Where each field of a title lives in Koha's MARC 21 record, in MARC-in-JSON: the record that <c>addBiblio</c> is
/// sent (brief 013, rule 7), the fields that are read back from <c>getBiblio</c> (rule 8), and the record that
/// <c>updateBiblio</c> is sent (brief 014, rule 3). All three use the one table <see cref="Places"/>, so that a field
/// is read from the place where it is written. The languages are the <c>$a</c> subfields of one <c>041</c> field, and
/// each tag is the <c>$a</c> of its own <c>690</c> field (brief 032, part 3).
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
    private const string LanguagesTag = "041";
    private const string ClassMarkTag = "084";
    private const string TagsTag = "690";

    /// <summary>The data fields of rule 7 and brief 032, part 3, in the order in which they are written.</summary>
    private static readonly FieldPlace[] Places =
    [
        new("020", Blank, Blank),
        new("041", Blank, Blank),
        new("084", Blank, Blank),
        new("100", '1', Blank),
        new("245", '1', '0'),
        new("264", Blank, '1'),
        new("490", '0', Blank),
        new("653", Blank, Blank),
        new("690", Blank, Blank),
        new("942", Blank, Blank),
    ];

    /// <summary>
    /// The record of rule 7, as UTF-8 JSON. A field is written only when it has a value, and a subfield only when it
    /// has a value. The languages are written in one <c>041</c> field, and each tag in a <c>690</c> field of its own, in
    /// the order chosen (brief 032, part 3).
    /// </summary>
    public static byte[] Write(NewTitle title)
    {
        ArgumentNullException.ThrowIfNull(title);
        var subfields = Subfields(title);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("leader", Leader);
            writer.WriteStartArray("fields");
            foreach (var place in Places)
            {
                if (place.Tag == TagsTag)
                {
                    foreach (var tag in title.TagIds)
                    {
                        WriteField(writer, place, [('a', tag)]);
                    }

                    continue;
                }

                (char Code, string Value)[] values =
                [
                    .. subfields[place.Tag]
                        .Where(subfield => subfield.Value is not null)
                        .Select(subfield => (subfield.Code, subfield.Value!)),
                ];
                if (values.Length > 0)
                {
                    WriteField(writer, place, values);
                }
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return stream.ToArray();
    }

    private static void WriteField(Utf8JsonWriter writer, FieldPlace place, (char Code, string Value)[] values)
    {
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

    /// <summary>
    /// The record <paramref name="source"/> with the places of rule 7 set to the values of <paramref name="title"/>,
    /// and every other field, subfield, and the leader unchanged (brief 014, rule 3), as UTF-8 JSON. Each place is
    /// the first subfield with its code in a field with its tag, in the order of the record, which is where
    /// <see cref="Read"/> reads it. A value replaces that subfield, or is added to the first field with the tag when no
    /// such field has the subfield, or is added in a new field, placed in the order of the tags, when the record has
    /// no field with the tag. An empty value removes the subfield, and the field too when no subfield is left.
    /// <c>084 $2</c> is written and removed together with <c>084 $a</c>, in the field that holds it. The <c>$a</c>
    /// subfields of the first <c>041</c> field are replaced by the languages, and every <c>690</c> field by the tags,
    /// in order (brief 032, rule 4). The source must be a record that <see cref="Read"/> accepted.
    /// </summary>
    public static byte[] Update(string source, NewTitle title)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(title);

        var record = JsonNode.Parse(source)!.AsObject();
        var fields = record["fields"]!.AsArray();
        var values = Subfields(title);
        foreach (var place in Places)
        {
            switch (place.Tag)
            {
                case ClassMarkTag:
                    SetClassMark(fields, place, title.ClassMark);
                    continue;
                case LanguagesTag:
                    SetLanguages(fields, place, title.LanguageIds);
                    continue;
                case TagsTag:
                    SetTags(fields, place, title.TagIds);
                    continue;
            }

            foreach (var (code, value) in values[place.Tag])
            {
                Set(fields, place, code, value);
            }
        }

        return Encoding.UTF8.GetBytes(record.ToJsonString());
    }

    /// <summary>
    /// The fields of rule 8: each is the value of the first subfield with its code in a field with its tag, in the
    /// order of the record, or null when the record has none or it is empty. The languages are the non-empty
    /// <c>$a</c> subfields of the first <c>041</c> field, and the tags the first non-empty <c>$a</c> of each
    /// <c>690</c> field, in the order of the record (brief 032, part 3). Returns null when the record is not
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

        var found = new List<(string Tag, List<(string Code, string Text)> Subfields)>();
        foreach (var field in fields.EnumerateArray())
        {
            if (field.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            foreach (var (tag, content) in ReadableJson.Properties(field))
            {
                if (!Places.Any(place => place.Tag == tag))
                {
                    continue;
                }

                if (ReadSubfields(content) is not { } subfields)
                {
                    return null;
                }

                found.Add((tag, subfields));
            }
        }

        string? Value(string tag, char code) =>
            found.Where(field => field.Tag == tag)
                .SelectMany(field => field.Subfields)
                .Where(subfield => subfield.Code == code.ToString())
                .Select(subfield => subfield.Text)
                .FirstOrDefault() is { Length: > 0 } value
                ? value
                : null;
        return new StoredTitle
        {
            Isbn = Value("020", 'a'),
            Binding = Value("020", 'q'),
            LanguageIds =
            [
                .. found.FirstOrDefault(field => field.Tag == LanguagesTag).Subfields?
                    .Where(subfield => subfield.Code == "a" && subfield.Text.Length > 0)
                    .Select(subfield => subfield.Text) ?? [],
            ],
            ClassMark = Value(ClassMarkTag, 'a'),
            Author = Value("100", 'a'),
            Title = Value("245", 'a'),
            Publisher = Value("264", 'b'),
            Series = Value("490", 'a'),
            Subject = Value("653", 'a'),
            Tags =
            [
                .. found.Where(field => field.Tag == TagsTag)
                    .Select(field => field.Subfields
                        .Where(subfield => subfield.Code == "a" && subfield.Text.Length > 0)
                        .Select(subfield => subfield.Text)
                        .FirstOrDefault())
                    .OfType<string>(),
            ],
            MaterialTypeId = Value("942", 'c'),
        };
    }

    /// <summary>
    /// The subfields of one data field, in order, or null when it does not have the shape of MARC-in-JSON: an object
    /// with an array <c>subfields</c> of objects, each of which holds codes with strings.
    /// </summary>
    private static List<(string Code, string Text)>? ReadSubfields(JsonElement content)
    {
        if (content.ValueKind != JsonValueKind.Object
            || !ReadableJson.Properties(content).TryGetValue("subfields", out var subfields)
            || subfields.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var read = new List<(string Code, string Text)>();
        foreach (var subfield in subfields.EnumerateArray())
        {
            if (subfield.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            foreach (var (code, value) in ReadableJson.Properties(subfield))
            {
                if (ReadableJson.Text(value) is not { } text)
                {
                    return null;
                }

                read.Add((code, text));
            }
        }

        return read;
    }

    /// <summary>
    /// The subfields of rule 7 for each tag of one field, in the order in which they are written; a value may be null.
    /// The tags, each in its own field, are not here.
    /// </summary>
    private static Dictionary<string, (char Code, string? Value)[]> Subfields(NewTitle title) => new()
    {
        ["020"] = [('a', title.Isbn), ('q', title.Binding)],
        [LanguagesTag] = [.. title.LanguageIds.Select(languageId => ('a', (string?)languageId))],
        [ClassMarkTag] = [('a', title.ClassMark), ('2', title.ClassMark is null ? null : ClassificationSource)],
        ["100"] = [('a', title.Author)],
        ["245"] = [('a', title.Title)],
        ["264"] = [('b', title.PublisherId)],
        ["490"] = [('a', title.SeriesId)],
        ["653"] = [('a', title.Subject)],
        ["942"] = [('c', title.MaterialTypeId)],
    };

    /// <summary>Sets or removes the first subfield <paramref name="code"/> of the place, as <see cref="Update"/> describes.</summary>
    private static void Set(JsonArray fields, FieldPlace place, char code, string? value)
    {
        var holder = FieldWith(fields, place.Tag, code);
        if (value is null)
        {
            if (holder is not null)
            {
                RemoveSubfield(fields, place.Tag, holder, code);
            }

            return;
        }

        holder ??= FieldWith(fields, place.Tag, code: null);
        if (holder is null)
        {
            InsertField(fields, place, [(code, value)]);
            return;
        }

        SetSubfield(holder, code, value);
    }

    /// <summary>The class mark in <c>084 $a</c>, with <c>$2 ncsclt</c> in the same field, or neither (brief 014, rule 3).</summary>
    private static void SetClassMark(JsonArray fields, FieldPlace place, string? classMark)
    {
        var holder = FieldWith(fields, place.Tag, 'a');
        if (classMark is null)
        {
            if (holder is not null)
            {
                RemoveSubfield(fields, place.Tag, holder, 'a');
                RemoveSubfield(fields, place.Tag, holder, '2');
            }

            return;
        }

        holder ??= FieldWith(fields, place.Tag, code: null);
        if (holder is null)
        {
            InsertField(fields, place, [('a', classMark), ('2', ClassificationSource)]);
            return;
        }

        SetSubfield(holder, 'a', classMark);
        SetSubfield(holder, '2', ClassificationSource);
    }

    /// <summary>
    /// Replaces the <c>$a</c> subfields of the first <c>041</c> field by the languages, in order, where its first
    /// <c>$a</c> was, or first when it had none, and keeps its other subfields (brief 032, rule 4). Adds the field when
    /// the record has none, and removes it when no subfield is left.
    /// </summary>
    private static void SetLanguages(JsonArray fields, FieldPlace place, IReadOnlyList<string> languageIds)
    {
        if (FieldWith(fields, place.Tag, code: null) is not { } holder)
        {
            if (languageIds.Count > 0)
            {
                InsertField(fields, place, [.. languageIds.Select(languageId => ('a', languageId))]);
            }

            return;
        }

        var subfields = (JsonArray)holder["subfields"]!;
        var position = -1;
        foreach (var subfield in SubfieldsOf(holder).Where(subfield => subfield.ContainsKey("a")).ToList())
        {
            if (position < 0)
            {
                position = subfields.IndexOf(subfield);
            }

            subfield.Remove("a");
            if (subfield.Count == 0)
            {
                subfields.Remove(subfield);
            }
        }

        var index = Math.Max(position, 0);
        foreach (var languageId in languageIds)
        {
            subfields.Insert(index++, new JsonObject { ["a"] = languageId });
        }

        if (subfields.Count == 0 && fields.OfType<JsonObject>().FirstOrDefault(wrapper => ReferenceEquals(wrapper[place.Tag], holder)) is { } emptied)
        {
            fields.Remove(emptied);
        }
    }

    /// <summary>
    /// Removes every <c>690</c> field and adds one for each tag, in order, placed in the order of the tags (brief 032,
    /// rule 4).
    /// </summary>
    private static void SetTags(JsonArray fields, FieldPlace place, IReadOnlyList<string> tagIds)
    {
        foreach (var wrapper in fields.OfType<JsonObject>().Where(wrapper => wrapper.ContainsKey(place.Tag)).ToList())
        {
            fields.Remove(wrapper);
        }

        foreach (var tagId in tagIds)
        {
            InsertField(fields, place, [('a', tagId)]);
        }
    }

    /// <summary>
    /// The content of the first field with <paramref name="tag"/> that holds the subfield <paramref name="code"/>, in
    /// the order of the record, or of the first field with the tag when <paramref name="code"/> is null.
    /// </summary>
    private static JsonObject? FieldWith(JsonArray fields, string tag, char? code) =>
        fields.OfType<JsonObject>()
            .Select(wrapper => wrapper[tag] as JsonObject)
            .FirstOrDefault(content => content is not null
                && (code is null || SubfieldsOf(content).Any(subfield => subfield.ContainsKey(code.Value.ToString()))));

    private static IEnumerable<JsonObject> SubfieldsOf(JsonObject content) =>
        content["subfields"] is JsonArray subfields ? subfields.OfType<JsonObject>() : [];

    /// <summary>Replaces the first subfield <paramref name="code"/>, or adds it: <c>$a</c> first, any other code last.</summary>
    private static void SetSubfield(JsonObject content, char code, string value)
    {
        var name = code.ToString();
        if (SubfieldsOf(content).FirstOrDefault(subfield => subfield.ContainsKey(name)) is { } existing)
        {
            existing[name] = value;
            return;
        }

        var subfields = (JsonArray)content["subfields"]!;
        var added = new JsonObject { [name] = value };
        if (code == 'a')
        {
            subfields.Insert(0, added);
        }
        else
        {
            subfields.Add(added);
        }
    }

    /// <summary>Removes the first subfield <paramref name="code"/> of the field, and the field when it has none left.</summary>
    private static void RemoveSubfield(JsonArray fields, string tag, JsonObject content, char code)
    {
        var name = code.ToString();
        var subfields = (JsonArray)content["subfields"]!;
        if (SubfieldsOf(content).FirstOrDefault(subfield => subfield.ContainsKey(name)) is { } existing)
        {
            existing.Remove(name);
            if (existing.Count == 0)
            {
                subfields.Remove(existing);
            }
        }

        if (subfields.Count == 0 && fields.OfType<JsonObject>().FirstOrDefault(wrapper => ReferenceEquals(wrapper[tag], content)) is { } emptied)
        {
            fields.Remove(emptied);
        }
    }

    /// <summary>Adds a field with the indicators of rule 7 before the first field whose tag comes after its tag.</summary>
    private static void InsertField(JsonArray fields, FieldPlace place, (char Code, string Value)[] subfields)
    {
        var field = new JsonObject
        {
            [place.Tag] = new JsonObject
            {
                ["ind1"] = place.Indicator1.ToString(),
                ["ind2"] = place.Indicator2.ToString(),
                ["subfields"] = new JsonArray([.. subfields.Select(subfield =>
                    (JsonNode)new JsonObject { [subfield.Code.ToString()] = subfield.Value })]),
            },
        };

        var index = fields.TakeWhile(existing => existing is not JsonObject wrapper
            || wrapper.Count == 0
            || string.CompareOrdinal(wrapper.First().Key, place.Tag) <= 0).Count();
        fields.Insert(index, field);
    }

    private sealed record FieldPlace(string Tag, char Indicator1, char Indicator2);
}
