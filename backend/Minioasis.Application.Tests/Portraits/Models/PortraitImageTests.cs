using Minioasis.Application.Portraits.Models;
using Minioasis.Application.Tests.Shared.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Portraits.Models;

public sealed class PortraitImageTests
{
    [Theory]
    [InlineData(PortraitSize.Standard, 12)]
    [InlineData(PortraitSize.Standard, 102_400)]
    [InlineData(PortraitSize.Thumbnail, 12)]
    [InlineData(PortraitSize.Thumbnail, 10_240)]
    public void Rule_2_accepts_a_webp_file_up_to_the_limit_of_its_size_and_keeps_the_bytes_unchanged(PortraitSize size, int length)
    {
        var bytes = WebPBytes.WebP(length);

        Assert.True(PortraitImage.TryCreate(size, bytes, out var image));
        Assert.Equal(size, image.Size);
        Assert.Equal(bytes, image.Content.ToArray());
    }

    [Theory]
    [InlineData(PortraitSize.Standard, 102_401)]
    [InlineData(PortraitSize.Thumbnail, 10_241)]
    public void Rule_2_refuses_a_webp_file_over_the_limit_of_its_size(PortraitSize size, int length)
    {
        Assert.False(PortraitImage.TryCreate(size, WebPBytes.WebP(length), out var image));
        Assert.Null(image);
    }

    [Fact]
    public void Rule_2_refuses_a_standard_sized_file_as_a_thumbnail()
    {
        Assert.False(PortraitImage.TryCreate(PortraitSize.Thumbnail, WebPBytes.WebP(50_000), out _));
    }

    [Theory]
    [InlineData(PortraitSize.Standard)]
    [InlineData(PortraitSize.Thumbnail)]
    public void Rule_2_refuses_an_empty_or_missing_part(PortraitSize size)
    {
        Assert.False(PortraitImage.TryCreate(size, [], out _));
        Assert.False(PortraitImage.TryCreate(size, null, out _));
    }

    [Fact]
    public void Rule_2_refuses_a_file_shorter_than_the_signature()
    {
        Assert.False(PortraitImage.TryCreate(PortraitSize.Thumbnail, WebPBytes.WebP(12)[..11], out _));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(8)]
    [InlineData(11)]
    public void Rule_2_refuses_a_file_whose_signature_differs_in_one_byte(int position)
    {
        var bytes = WebPBytes.WebP(100);
        bytes[position] = (byte)'X';

        Assert.False(PortraitImage.TryCreate(PortraitSize.Standard, bytes, out _));
    }

    [Fact]
    public void Rule_2_refuses_a_jpeg_and_a_png_file()
    {
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1];
        byte[] png = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D, (byte)'I'];

        Assert.False(PortraitImage.TryCreate(PortraitSize.Standard, jpeg, out _));
        Assert.False(PortraitImage.TryCreate(PortraitSize.Standard, png, out _));
    }
}
