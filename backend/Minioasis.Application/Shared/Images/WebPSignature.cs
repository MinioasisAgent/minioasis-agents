namespace Minioasis.Application.Shared.Images;

/// <summary>
/// The check that a file is a WebP image, as brief 012, rule 2, defines it for a cover and brief 018, rule 2, reuses
/// it for a portrait: bytes 0 to 3 are <c>RIFF</c>, and bytes 8 to 11 are <c>WEBP</c>. The rest of the file is
/// neither decoded nor checked.
/// </summary>
internal static class WebPSignature
{
    /// <summary>A WebP file needs at least the twelve bytes that hold its signature.</summary>
    private const int Length = 12;

    /// <summary>Whether <paramref name="content"/> starts with the WebP signature. An empty file has none.</summary>
    public static bool IsPresentIn(ReadOnlySpan<byte> content) =>
        content.Length >= Length
        && content[..4].SequenceEqual("RIFF"u8)
        && content.Slice(8, 4).SequenceEqual("WEBP"u8);
}
