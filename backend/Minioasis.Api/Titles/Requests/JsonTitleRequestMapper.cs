using Minioasis.Api.Shared.Requests;
using Minioasis.Application.Shared.Requests;
using Minioasis.Application.Titles.Requests;
using System.Text.Json;

namespace Minioasis.Api.Titles.Requests;

/// <summary>
/// Converts the bodies of <c>addTitle</c> and <c>updateTitle</c>, and of <c>addCopy</c> and <c>updateCopy</c>, into the
/// requests of their use cases. It decides nothing about a field's value: it reports each field as a string, as
/// absent, or as not valid, and the price as a number, as absent, or as not valid, and Application applies every rule
/// of brief 013, part 3, and brief 031, rule 1 (CD-002). A field is not valid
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
            ClassMark = Field(body, "classMark"),
            Author = Field(body, "author"),
            Publisher = Field(body, "publisher"),
            Subject = Field(body, "subject"),
            LanguageId = Field(body, "languageId"),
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
            Source = Field(body, "source"),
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
