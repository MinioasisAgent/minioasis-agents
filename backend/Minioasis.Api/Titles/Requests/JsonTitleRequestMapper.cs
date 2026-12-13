using Minioasis.Api.Shared.Requests;
using Minioasis.Application.Shared.Requests;
using Minioasis.Application.Titles.Requests;
using System.Text.Json;

namespace Minioasis.Api.Titles.Requests;

/// <summary>
/// Converts the bodies of <c>addTitle</c> and <c>updateTitle</c>, and of <c>addCopy</c> and <c>updateCopy</c>, into the
/// requests of their use cases. It decides nothing about a field's value: it reports each field as a string, as
/// absent, or as not valid, and the price as a number, as absent, or as not valid, and Application applies every rule
/// of brief 013, part 3, brief 031, rule 1, and brief 032, part 3 (CD-002). A field is not valid
/// when its value is of the wrong JSON type, or when it is a JSON string that cannot be read as text, because it holds
/// an unpaired surrogate escape such as <c>"\ud800"</c> or bytes that are not valid UTF-8.
/// </summary>
internal static class JsonTitleRequestMapper
{
    public static async Task<AddTitleRequest> ReadAddTitleAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        using var document = await ReadObjectAsync(request, cancellationToken);
        if (document is null)
        {
            return AddTitleRequest.Malformed;
        }

        var body = JsonRequestBody.ReadableProperties(document.RootElement);
        return new AddTitleRequest
        {
            Title = Field(body, "title"),
            MaterialTypeId = Field(body, "materialTypeId"),
            Isbn = Field(body, "isbn"),
            NoIsbn = Flag(body, "noIsbn"),
            ClassMark = Field(body, "classMark"),
            Author = Field(body, "author"),
            PublisherId = Field(body, "publisherId"),
            SeriesId = Field(body, "seriesId"),
            Subject = Field(body, "subject"),
            LanguageIds = TextList(body, "languageIds"),
            TagIds = TextList(body, "tagIds"),
            Binding = Field(body, "binding"),
        };
    }

    public static async Task<AddCopyRequest> ReadAddCopyAsync(string id, HttpRequest request, CancellationToken cancellationToken)
    {
        using var document = await ReadObjectAsync(request, cancellationToken);
        if (document is null)
        {
            return new AddCopyRequest(id) { IsMalformed = true };
        }

        var body = JsonRequestBody.ReadableProperties(document.RootElement);
        return new AddCopyRequest(id)
        {
            Barcode = Field(body, "barcode"),
            ShelfMark = Field(body, "shelfMark"),
            SourceId = Field(body, "sourceId"),
            Price = Number(body, "price"),
        };
    }

    /// <summary>
    /// The body as a JSON object, or null when the content type is not <c>application/json</c> or the body is not a
    /// JSON object.
    /// </summary>
    private static async Task<JsonDocument?> ReadObjectAsync(HttpRequest request, CancellationToken cancellationToken)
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

        if (document.RootElement.ValueKind != JsonValueKind.Object)
        {
            document.Dispose();
            return null;
        }

        return document;
    }

    /// <summary>A missing property and <c>null</c> are absent; a value of another JSON type is not valid.</summary>
    private static SubmittedField Field(IReadOnlyDictionary<string, JsonElement> body, string name)
    {
        if (!body.TryGetValue(name, out var value))
        {
            return SubmittedField.Absent;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => Text(value),
            JsonValueKind.Null => SubmittedField.Absent,
            _ => SubmittedField.WrongType,
        };
    }

    /// <summary>
    /// A JSON <c>true</c> or <c>false</c> is its value; a missing property, <c>null</c>, and a value of another JSON type
    /// give <c>null</c>, which the contract does not allow for a required boolean (brief 032, part 3).
    /// </summary>
    private static bool? Flag(IReadOnlyDictionary<string, JsonElement> body, string name) =>
        body.TryGetValue(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? value.GetBoolean()
            : null;

    /// <summary>
    /// A missing property and <c>null</c> are absent; an array whose elements are all strings that can be read as text
    /// is their list, in order; any other value, an array with an element of another JSON type included, is not valid
    /// (brief 032, part 3).
    /// </summary>
    private static SubmittedTextList TextList(IReadOnlyDictionary<string, JsonElement> body, string name)
    {
        if (!body.TryGetValue(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return SubmittedTextList.Absent;
        }

        if (value.ValueKind != JsonValueKind.Array)
        {
            return SubmittedTextList.WrongType;
        }

        var texts = new List<string>();
        foreach (var element in value.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.String || Text(element).Text is not { } text)
            {
                return SubmittedTextList.WrongType;
            }

            texts.Add(text);
        }

        return SubmittedTextList.Of(texts);
    }

    /// <summary>
    /// A missing property and <c>null</c> are absent; a JSON number is its value, or out of range when a decimal cannot
    /// hold it; a value of another JSON type is not valid (brief 031, rule 1).
    /// </summary>
    private static SubmittedNumber Number(IReadOnlyDictionary<string, JsonElement> body, string name)
    {
        if (!body.TryGetValue(name, out var value))
        {
            return SubmittedNumber.Absent;
        }

        return value.ValueKind switch
        {
            JsonValueKind.Number => value.TryGetDecimal(out var number) ? SubmittedNumber.Of(number) : SubmittedNumber.OutOfRange,
            JsonValueKind.Null => SubmittedNumber.Absent,
            _ => SubmittedNumber.WrongType,
        };
    }

    private static SubmittedField Text(JsonElement value)
    {
        try
        {
            return SubmittedField.Of(value.GetString()!);
        }
        catch (InvalidOperationException)
        {
            return SubmittedField.WrongType;
        }
    }
}
