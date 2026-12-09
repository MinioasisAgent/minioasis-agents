using Minioasis.Api.Shared.Requests;
using Minioasis.Application.Returns.Requests;
using System.Text.Json;

namespace Minioasis.Api.Returns.Requests;

/// <summary>
/// Converts the body of <c>returnBook</c> into the request of the use case (brief 008, part 3). It decides nothing
/// about the barcode: Application removes the white space and checks the length (CD-002).
/// </summary>
internal static class JsonReturnBookRequestMapper
{
    private static readonly ReturnBookRequest Malformed = new(Barcode: null);

    /// <summary>
    /// Reads the body. A content type that is not <c>application/json</c>, a body that is not a JSON object, and a
    /// <c>barcode</c> that is missing or not a string give a request without a barcode. A string that cannot be read as
    /// text, because it holds an unpaired surrogate escape or bytes that are not valid UTF-8, is not a string either.
    /// Other properties are ignored, as in the bodies of brief 003.
    /// </summary>
    public static async Task<ReturnBookRequest> ReadAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!JsonRequestBody.IsJson(request.ContentType))
        {
            return Malformed;
        }

        JsonDocument document;
        try
        {
            document = await JsonDocument.ParseAsync(request.Body, cancellationToken: cancellationToken);
        }
        catch (JsonException)
        {
            return Malformed;
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !JsonRequestBody.ReadableProperties(document.RootElement).TryGetValue("barcode", out var barcode)
                || barcode.ValueKind != JsonValueKind.String)
            {
                return Malformed;
            }

            try
            {
                return new ReturnBookRequest(barcode.GetString());
            }
            catch (InvalidOperationException)
            {
                return Malformed;
            }
        }
    }
}
