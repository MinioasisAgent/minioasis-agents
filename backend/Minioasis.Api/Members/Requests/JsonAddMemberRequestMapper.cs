using Minioasis.Application.Members.Requests;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Api.Members.Requests;

/// <summary>
/// Converts the body of <c>addMember</c> into the request of the use case. It decides nothing about a field's value:
/// it reports each field as a string, as absent, or as not valid, and Application applies every rule in the order of
/// brief 003, part 3 (part 7, "The order of the checks"; CD-002). A field is not valid when its value is of the wrong
/// JSON type, or when it is a JSON string that cannot be read as text (see <see cref="Text"/>).
/// </summary>
internal static class JsonAddMemberRequestMapper
{
    private const string JsonMediaType = "application/json";

    /// <summary>
    /// Reads the body. A content type that is not <c>application/json</c>, or a body that is not a JSON object, gives
    /// <see cref="AddMemberRequest.Malformed"/>.
    /// </summary>
    public static async Task<AddMemberRequest> ReadAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!IsJson(request.ContentType))
        {
            return AddMemberRequest.Malformed;
        }

        JsonDocument document;
        try
        {
            document = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken);
        }
        catch (JsonException)
        {
            return AddMemberRequest.Malformed;
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return AddMemberRequest.Malformed;
            }

            var body = ReadableProperties(document.RootElement);

            return new AddMemberRequest
            {
                FirstName = Field(body, "firstName"),
                LastName = Field(body, "lastName"),
                ChineseName = Field(body, "chineseName"),
                DateEnrolled = Field(body, "dateEnrolled"),
                ExpiryDate = Field(body, "expiryDate"),
                MemberTypeId = Field(body, "memberTypeId"),
                GroupId = Field(body, "groupId"),
                Gender = Field(body, "gender"),
                Ic = Field(body, "ic"),
                Mobile = Field(body, "mobile"),
                Email = Field(body, "email"),
                AddressLine1 = Field(body, "addressLine1"),
                AddressLine2 = Field(body, "addressLine2"),
                City = Field(body, "city"),
                State = Field(body, "state"),
                Postcode = Field(body, "postcode"),
                Country = Field(body, "country"),
                Note = Field(body, "note"),
            };
        }
    }

    /// <summary>
    /// The media type, compared without regard to letter case; a parameter such as a charset is allowed. The bodies of
    /// brief 004 use the same rule.
    /// </summary>
    internal static bool IsJson(string? contentType) =>
        MediaTypeHeaderValue.TryParse(contentType, out var mediaType)
        && string.Equals(mediaType.MediaType, JsonMediaType, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The properties of the body by name, compared exactly. When a name occurs more than once, the last one counts,
    /// as with System.Text.Json's deserializer. A name that cannot be read as text, because it holds an unpaired
    /// surrogate escape such as <c>"\ud800"</c>, is none of the contract's names, so that property is ignored like any
    /// other property that the contract does not name. The bodies of brief 004 are read the same way.
    /// </summary>
    internal static Dictionary<string, JsonElement> ReadableProperties(JsonElement body)
    {
        var properties = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in body.EnumerateObject())
        {
            string name;
            try
            {
                name = property.Name;
            }
            catch (InvalidOperationException)
            {
                continue;
            }

            properties[name] = property.Value;
        }

        return properties;
    }

    /// <summary>
    /// A missing property and <c>null</c> are absent; a value of another JSON type is not valid.
    /// </summary>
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
    /// A JSON string that cannot be read as text is reported as not valid, like a value of the wrong JSON type, so
    /// that Application answers with the code of the field in the order of brief 003, part 3. A string cannot be read
    /// when it holds an unpaired surrogate escape such as <c>"\ud800"</c>, which a browser writes for a broken emoji,
    /// or bytes that are not valid UTF-8: System.Text.Json accepts both when it parses the body, and throws
    /// <see cref="InvalidOperationException"/> only when the string is read.
    /// </summary>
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
