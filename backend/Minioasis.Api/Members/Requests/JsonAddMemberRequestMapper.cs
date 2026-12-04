using Minioasis.Application.Members.Requests;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Minioasis.Api.Members.Requests;

/// <summary>
/// Converts the body of <c>addMember</c> into the request of the use case. It decides nothing about a field's value:
/// it reports each field as a string, as absent, or as being of the wrong JSON type, and Application applies every
/// rule in the order of brief 003, part 3 (part 7, "The order of the checks"; CD-002).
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
            var body = document.RootElement;
            if (body.ValueKind != JsonValueKind.Object)
            {
                return AddMemberRequest.Malformed;
            }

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

    /// <summary>A property name is compared exactly. A missing property and <c>null</c> are absent.</summary>
    private static SubmittedField Field(JsonElement body, string name)
    {
        if (!body.TryGetProperty(name, out var value))
        {
            return SubmittedField.Absent;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => SubmittedField.Of(value.GetString()!),
            JsonValueKind.Null => SubmittedField.Absent,
            _ => SubmittedField.WrongType,
        };
    }
}
