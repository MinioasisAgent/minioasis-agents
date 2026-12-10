using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;

namespace Minioasis.Api.Shared.Requests;

/// <summary>
/// The body of <c>putTitleCover</c> and <c>putPatronPortrait</c>: <c>multipart/form-data</c> with exactly the parts
/// <c>standard</c> and <c>thumbnail</c> (brief 012, part 3; brief 018, part 3). It decides only whether the body has
/// that shape; Application checks the contents of the parts (CD-002).
/// </summary>
internal static class MultipartImageBody
{
    private const string MultipartFormData = "multipart/form-data";
    private const string FormData = "form-data";
    private const string StandardPart = "standard";
    private const string ThumbnailPart = "thumbnail";

    /// <summary>
    /// Reads the two parts, or returns <c>null</c>. A content type that is not <c>multipart/form-data</c> with a
    /// boundary, a body that is not valid multipart, a part without a form-data name, a part with another name, a name
    /// that occurs twice, and a missing part all give <c>null</c>. Each part's own content type is not checked:
    /// Application checks the bytes.
    /// </summary>
    public static async Task<(byte[] Standard, byte[] Thumbnail)?> ReadPartsAsync(
        HttpRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!MediaTypeHeaderValue.TryParse(request.ContentType, out var mediaType)
            || !string.Equals(mediaType.MediaType.Value, MultipartFormData, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var boundary = HeaderUtilities.RemoveQuotes(mediaType.Boundary).Value;
        if (string.IsNullOrEmpty(boundary))
        {
            return null;
        }

        var parts = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        try
        {
            var reader = new MultipartReader(boundary, request.Body);
            while (await reader.ReadNextSectionAsync(cancellationToken) is { } section)
            {
                // A part with a file name counts like one without: a browser's FormData names each Blob "blob".
                if (!ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out var disposition)
                    || !disposition.DispositionType.Equals(FormData, StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                var name = HeaderUtilities.RemoveQuotes(disposition.Name).Value;
                if (name is not (StandardPart or ThumbnailPart) || parts.ContainsKey(name))
                {
                    return null;
                }

                using var content = new MemoryStream();
                await section.Body.CopyToAsync(content, cancellationToken);
                parts[name] = content.ToArray();
            }
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException
            && !cancellationToken.IsCancellationRequested)
        {
            // The body is not valid multipart, or it ended before its closing boundary.
            return null;
        }

        return parts.TryGetValue(StandardPart, out var standard) && parts.TryGetValue(ThumbnailPart, out var thumbnail)
            ? (standard, thumbnail)
            : null;
    }
}
