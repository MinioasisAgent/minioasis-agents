namespace Minioasis.Application.Tests.Covers.TestDoubles;

/// <summary>
/// Byte arrays that do or do not satisfy rule 2 of brief 012. Only the signature and the length matter to the backend.
/// </summary>
internal static class CoverBytes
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
