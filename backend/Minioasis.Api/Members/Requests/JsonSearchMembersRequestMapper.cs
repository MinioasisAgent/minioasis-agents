using Minioasis.Api.Shared.Requests;
using Minioasis.Application.Members.Requests;
using System.Text.Json;

namespace Minioasis.Api.Members.Requests;

/// <summary>
/// Converts the body of <c>searchMembers</c> into the request of the use case (brief 006, part 3). It decides nothing
/// about the text: Application removes the white space and checks the length (CD-002).
/// </summary>
internal static class JsonSearchMembersRequestMapper
{
    /// <summary>
    /// Reads the body. A content type that is not <c>application/json</c>, by the rule of <c>addMember</c>, a body that is
    /// not a JSON object, and a <c>text</c> that is missing or not a string give <see cref="SearchMembersRequest.Malformed"/>.
    /// A string that cannot be read as text, because it holds an unpaired surrogate escape or bytes that are not valid
    /// UTF-8, is not a string either. Other properties are ignored, as in the bodies of brief 003.
    /// </summary>
    public static async Task<SearchMembersRequest> ReadAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!JsonRequestBody.IsJson(request.ContentType))
        {
            return SearchMembersRequest.Malformed;
        }

        JsonDocument document;
        try
        {
            document = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken);
        }
        catch (JsonException)
        {
            return SearchMembersRequest.Malformed;
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !JsonRequestBody.ReadableProperties(document.RootElement).TryGetValue("text", out var text)
                || text.ValueKind != JsonValueKind.String)
            {
                return SearchMembersRequest.Malformed;
            }

            try
            {
                return new SearchMembersRequest(text.GetString());
            }
            catch (InvalidOperationException)
            {
                return SearchMembersRequest.Malformed;
            }
        }
    }
}
