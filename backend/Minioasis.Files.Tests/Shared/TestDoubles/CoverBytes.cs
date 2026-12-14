using Minioasis.Application.Covers.Models;
using Minioasis.Application.Shared.Images;
using Minioasis.Application.Titles.Models;
using Xunit;

namespace Minioasis.Files.Tests.Shared.TestDoubles;

/// <summary>
/// Cover images for the tests: bytes with the WebP signature, so that Application accepts them. The storage itself
/// does not look at the bytes.
/// </summary>
internal static class CoverBytes
{
    public static CoverImage Image(ImageSize size, int length, byte fill)
    {
        var bytes = Enumerable.Range(0, length).Select(index => (byte)(fill + index)).ToArray();
        "RIFF"u8.CopyTo(bytes);
        "WEBP"u8.CopyTo(bytes.AsSpan(8));
        Assert.True(CoverImage.TryCreate(size, bytes, out var image));
        return image;
    }

    public static TitleId Title(int number)
    {
        Assert.True(TitleId.TryCreate(number.ToString(System.Globalization.CultureInfo.InvariantCulture), out var titleId));
        return titleId;
    }
}
