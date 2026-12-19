using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Portraits.Models;
using Minioasis.Application.Shared.Images;
using Xunit;

namespace Minioasis.Files.Tests.Shared.TestDoubles;

/// <summary>
/// Portrait images for the tests: bytes with the WebP signature, so that Application accepts them. The storage itself
/// does not look at the bytes.
/// </summary>
internal static class PortraitBytes
{
    public static PortraitImage Image(ImageSize size, int length, byte fill)
    {
        var bytes = Enumerable.Range(0, length).Select(index => (byte)(fill + index)).ToArray();
        "RIFF"u8.CopyTo(bytes);
        "WEBP"u8.CopyTo(bytes.AsSpan(8));
        Assert.True(PortraitImage.TryCreate(size, bytes, out var image));
        return image;
    }

    public static PatronId Patron(int number)
    {
        Assert.True(PatronId.TryCreate(number, out var patronId));
        return patronId;
    }
}
