using System.Net.Http.Headers;
using System.Text;

namespace Minioasis.Api.Tests.Shared.TestDoubles;

/// <summary>
/// The bodies of <c>putTitleCover</c> and <c>putPatronPortrait</c> that the tests send: the one the frontend sends,
/// and broken ones.
/// </summary>
internal static class ImageBodies
{
    /// <summary>A file of <paramref name="length"/> bytes (at least 12) with the WebP signature.</summary>
    public static byte[] WebP(int length, byte fill = 0x5A)
    {
        var bytes = Enumerable.Range(0, length).Select(index => (byte)(fill + index)).ToArray();
        "RIFF"u8.CopyTo(bytes);
        "WEBP"u8.CopyTo(bytes.AsSpan(8));
        return bytes;
    }

    /// <summary>
    /// A multipart body with one file part for each pair, as a browser's <c>FormData</c> sends a <c>Blob</c>: the
    /// file name <c>blob</c> and the content type <c>image/webp</c>.
    /// </summary>
    public static MultipartFormDataContent Multipart(params (string Name, byte[] Content)[] parts)
    {
        var body = new MultipartFormDataContent();
        foreach (var (name, content) in parts)
        {
            var part = new ByteArrayContent(content);
            part.Headers.ContentType = new MediaTypeHeaderValue("image/webp");
            body.Add(part, name, "blob");
        }

        return body;
    }

    /// <summary>A body written byte for byte, for multipart that <see cref="MultipartFormDataContent"/> cannot make.</summary>
    public static ByteArrayContent Raw(string text, string contentType = "multipart/form-data; boundary=edge")
    {
        var body = new ByteArrayContent(Encoding.ASCII.GetBytes(text.ReplaceLineEndings("\r\n")));
        body.Headers.TryAddWithoutValidation("Content-Type", contentType);
        return body;
    }
}
