using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;
using Minioasis.Application.Covers.Requests;

namespace Minioasis.Api.Covers.Requests;

/// <summary>
/// Converts the route value and the body of <c>putTitleCover</c> into the request of the use case (brief 012, part 3).
/// It decides only whether the body holds exactly the parts <c>standard</c> and <c>thumbnail</c>; Application checks
/// their contents (CD-002).
/// </summary>
internal static class MultipartStoreTitleCoverRequestMapper
{
    private const string MultipartFormData = "multipart/form-data";
    private const string FormData = "form-data";
    private const string StandardPart = "standard";
    private const string ThumbnailPart = "thumbnail";

    /// <summary>
    /// Reads the body. A content type that is not <c>multipart/form-data</c> with a boundary, a body that is not valid
    /// multipart, a part without a form-data name, a part with another name, a name that occurs twice, and a missing
    /// part all give a request without parts. Each part's own content type is not checked: Application checks the
    /// bytes.
    /// </summary>
    public static async Task<StoreTitleCoverRequest> ReadAsync(string id, HttpRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var malformed = new StoreTitleCoverRequest(id, Standard: null, Thumbnail: null);
        if (!MediaTypeHeaderValue.TryParse(request.ContentType, out var mediaType)
            || !string.Equals(mediaType.MediaType.Value, MultipartFormData, StringComparison.OrdinalIgnoreCase))
        {
            return malformed;
        }

        var boundary = HeaderUtilities.RemoveQuotes(mediaType.Boundary).Value;
        if (string.IsNullOrEmpty(boundary))
        {
            return malformed;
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
                    return malformed;
                }

                var name = HeaderUtilities.RemoveQuotes(disposition.Name).Value;
                if (name is not (StandardPart or ThumbnailPart) || parts.ContainsKey(name))
                {
                    return malformed;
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
            return malformed;
        }

        return parts.TryGetValue(StandardPart, out var standard) && parts.TryGetValue(ThumbnailPart, out var thumbnail)
            ? new StoreTitleCoverRequest(id, standard, thumbnail)
            : malformed;
    }
}
