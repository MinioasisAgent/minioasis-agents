using Minioasis.Application.Shared.Images;
using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Portraits.Models;

/// <summary>
/// One image of a portrait that satisfies rule 2 of brief 018: a WebP file within the byte limit of its size. The
/// bytes are kept unchanged; the backend neither decodes nor modifies them.
/// </summary>
public sealed class PortraitImage
{
    /// <summary>The largest standard image, in bytes: twice the target of 50 KB.</summary>
    public const int StandardMaximumBytes = 102_400;

    /// <summary>The largest thumbnail, in bytes: twice the target of 5 KB.</summary>
    public const int ThumbnailMaximumBytes = 10_240;

    private PortraitImage(PortraitSize size, ReadOnlyMemory<byte> content)
    {
        Size = size;
        Content = content;
    }

    public PortraitSize Size
    {
        get;
    }

    public ReadOnlyMemory<byte> Content
    {
        get;
    }

    /// <summary>
    /// Accepts <paramref name="content"/> when it has the WebP signature and its length is at most the limit of
    /// <paramref name="size"/>. An empty part is refused, because it has no signature.
    /// </summary>
    public static bool TryCreate(PortraitSize size, byte[]? content, [NotNullWhen(true)] out PortraitImage? image)
    {
        image = content is not null && WebPSignature.IsPresentIn(content) && content.Length <= MaximumBytes(size)
            ? new PortraitImage(size, content)
            : null;
        return image is not null;
    }

    public static int MaximumBytes(PortraitSize size) => size switch
    {
        PortraitSize.Standard => StandardMaximumBytes,
        PortraitSize.Thumbnail => ThumbnailMaximumBytes,
        _ => throw new ArgumentOutOfRangeException(nameof(size), size, "The size is not a portrait size."),
    };
}
