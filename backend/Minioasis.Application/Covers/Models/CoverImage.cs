using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Covers.Models;

/// <summary>
/// One image of a cover photo that satisfies rule 2 of brief 012: a WebP file within the byte limit of its size. The
/// bytes are kept unchanged; the backend neither decodes nor modifies them.
/// </summary>
public sealed class CoverImage
{
    /// <summary>The largest standard image, in bytes: twice the target of 100 KB.</summary>
    public const int StandardMaximumBytes = 204_800;

    /// <summary>The largest thumbnail, in bytes: twice the target of 10 KB.</summary>
    public const int ThumbnailMaximumBytes = 20_480;

    /// <summary>A WebP file needs at least the twelve bytes that hold its signature.</summary>
    private const int SignatureLength = 12;

    private CoverImage(CoverSize size, ReadOnlyMemory<byte> content)
    {
        Size = size;
        Content = content;
    }

    public CoverSize Size
    {
        get;
    }

    public ReadOnlyMemory<byte> Content
    {
        get;
    }

    /// <summary>
    /// Accepts <paramref name="content"/> when bytes 0 to 3 are <c>RIFF</c>, bytes 8 to 11 are <c>WEBP</c>, and its
    /// length is at most the limit of <paramref name="size"/>. An empty part is refused, because it has no signature.
    /// </summary>
    public static bool TryCreate(CoverSize size, byte[]? content, [NotNullWhen(true)] out CoverImage? image)
    {
        image = content is not null && HasWebPSignature(content) && content.Length <= MaximumBytes(size)
            ? new CoverImage(size, content)
            : null;
        return image is not null;
    }

    public static int MaximumBytes(CoverSize size) => size switch
    {
        CoverSize.Standard => StandardMaximumBytes,
        CoverSize.Thumbnail => ThumbnailMaximumBytes,
        _ => throw new ArgumentOutOfRangeException(nameof(size), size, "The size is not a cover size."),
    };

    private static bool HasWebPSignature(byte[] content) =>
        content.Length >= SignatureLength
        && content.AsSpan(0, 4).SequenceEqual("RIFF"u8)
        && content.AsSpan(8, 4).SequenceEqual("WEBP"u8);
}
