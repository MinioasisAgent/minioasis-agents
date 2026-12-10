using Minioasis.Api.Shared.Requests;
using Minioasis.Application.Patrons.Requests;
using System.Text.Json;

namespace Minioasis.Api.Patrons.Requests;

/// <summary>
/// Converts the body of <c>searchPatrons</c> into the request of the use case (brief 006, part 3). It decides nothing
/// about the text: Application removes the white space and checks the length (CD-002).
/// </summary>
internal static class JsonSearchPatronsRequestMapper
{
    /// <summary>
    /// Reads the body. A content type that is not <c>application/json</c>, by the rule of <c>addPatron</c>, a body that is
    /// not a JSON object, and a <c>text</c> that is missing or not a string give <see cref="SearchPatronsRequest.Malformed"/>.
    /// A string that cannot be read as text, because it holds an unpaired surrogate escape or bytes that are not valid
    /// UTF-8, is not a string either. Other properties are ignored, as in the bodies of brief 003.
    /// </summary>
    public static async Task<SearchPatronsRequest> ReadAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!JsonRequestBody.IsJson(request.ContentType))
        {
            return SearchPatronsRequest.Malformed;
        }

        JsonDocument document;
        try
        {
            document = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken);
        }
        catch (JsonException)
        {
            return SearchPatronsRequest.Malformed;
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !JsonRequestBody.ReadableProperties(document.RootElement).TryGetValue("text", out var text)
                || text.ValueKind != JsonValueKind.String)
            {
                return SearchPatronsRequest.Malformed;
            }

            try
            {
                return new SearchPatronsRequest(text.GetString());
            }
            catch (InvalidOperationException)
            {
                return SearchPatronsRequest.Malformed;
            }
        }
    }
}
