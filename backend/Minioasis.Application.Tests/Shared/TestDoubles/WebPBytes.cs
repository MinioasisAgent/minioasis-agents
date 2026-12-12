namespace Minioasis.Application.Tests.Shared.TestDoubles;

/// <summary>
/// Byte arrays for rule 2 of brief 012 and of brief 018. Only the signature and the length matter to the backend.
/// </summary>
internal static class WebPBytes
{
    /// <summary>A file of <paramref name="length"/> bytes (at least 12) with the WebP signature.</summary>
    public static byte[] WebP(int length, byte fill = 0x5A)
    {
        var bytes = Enumerable.Repeat(fill, length).ToArray();
        "RIFF"u8.CopyTo(bytes);
        "WEBP"u8.CopyTo(bytes.AsSpan(8));
        return bytes;
    }
}
