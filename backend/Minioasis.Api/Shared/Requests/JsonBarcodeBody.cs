using System.Text.Json;

namespace Minioasis.Api.Shared.Requests;

/// <summary>
/// Reads the body <c>{"barcode": "…"}</c> that checking out a book (brief 007), returning a book (brief 008), and
/// renewing a loan by barcode (brief 021) share. It decides nothing about the barcode: Application removes the white
/// space and checks the length (CD-002).
/// </summary>
internal static class JsonBarcodeBody
{
    /// <summary>
    /// Returns the barcode as the client sent it. A content type that is not <c>application/json</c>, a body that is not
    /// a JSON object, and a <c>barcode</c> that is missing or not a string give <c>null</c>. A string that cannot be read
    /// as text, because it holds an unpaired surrogate escape or bytes that are not valid UTF-8, is not a string either.
    /// Other properties are ignored, as in the bodies of brief 003.
    /// </summary>
    public static async Task<string?> ReadBarcodeAsync(HttpRequest request, CancellationToken cancellationToken)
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

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object
                || !JsonRequestBody.ReadableProperties(document.RootElement).TryGetValue("barcode", out var barcode)
                || barcode.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            try
            {
                return barcode.GetString();
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }
    }
}
