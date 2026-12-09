using Minioasis.Application.Covers.Models;
using Minioasis.Application.Tests.Covers.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Covers.Models;

public sealed class CoverImageTests
{
    [Theory]
    [InlineData(CoverSize.Standard, 12)]
    [InlineData(CoverSize.Standard, 204_800)]
    [InlineData(CoverSize.Thumbnail, 12)]
    [InlineData(CoverSize.Thumbnail, 20_480)]
    public void Rule_2_accepts_a_webp_file_up_to_the_limit_of_its_size_and_keeps_the_bytes_unchanged(CoverSize size, int length)
    {
        var bytes = CoverBytes.WebP(length);

        Assert.True(CoverImage.TryCreate(size, bytes, out var image));
        Assert.Equal(size, image.Size);
        Assert.Equal(bytes, image.Content.ToArray());
    }

    [Theory]
    [InlineData(CoverSize.Standard, 204_801)]
    [InlineData(CoverSize.Thumbnail, 20_481)]
    public void Rule_2_refuses_a_webp_file_over_the_limit_of_its_size(CoverSize size, int length)
    {
        Assert.False(CoverImage.TryCreate(size, CoverBytes.WebP(length), out var image));
        Assert.Null(image);
    }

    [Fact]
    public void Rule_2_refuses_a_standard_sized_file_as_a_thumbnail()
    {
        Assert.False(CoverImage.TryCreate(CoverSize.Thumbnail, CoverBytes.WebP(30_000), out _));
    }

    [Theory]
    [InlineData(CoverSize.Standard)]
    [InlineData(CoverSize.Thumbnail)]
    public void Rule_2_refuses_an_empty_or_missing_part(CoverSize size)
    {
        Assert.False(CoverImage.TryCreate(size, [], out _));
        Assert.False(CoverImage.TryCreate(size, null, out _));
    }

    [Fact]
    public void Rule_2_refuses_a_file_shorter_than_the_signature()
    {
        Assert.False(CoverImage.TryCreate(CoverSize.Standard, CoverBytes.WebP(12)[..11], out _));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(8)]
    [InlineData(11)]
    public void Rule_2_refuses_a_file_whose_signature_differs_in_one_byte(int position)
    {
        var bytes = CoverBytes.WebP(100);
        bytes[position] = (byte)'X';

        Assert.False(CoverImage.TryCreate(CoverSize.Standard, bytes, out _));
    }

    [Fact]
    public void Rule_2_refuses_a_jpeg_and_a_png_file()
    {
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0, 1, 1];
        byte[] png = [0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D, (byte)'I'];

        Assert.False(CoverImage.TryCreate(CoverSize.Standard, jpeg, out _));
        Assert.False(CoverImage.TryCreate(CoverSize.Standard, png, out _));
    }
}
