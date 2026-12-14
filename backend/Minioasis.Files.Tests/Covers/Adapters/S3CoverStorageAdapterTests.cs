using Minioasis.Application.Shared.Files;
using Minioasis.Application.Shared.Images;
using Minioasis.Files.Tests.Shared.TestDoubles;
using Xunit;

namespace Minioasis.Files.Tests.Covers.Adapters;

/// <summary>
/// The cover adapter's own part against the real throwaway storage (brief 012, decision 9): its bucket
/// <c>catalogue</c>, its keys, and the content type <c>image/webp</c>. <c>FileStorageTests</c> and
/// <c>FileStorageConnectionTests</c> test the storage calls and their failures, which covers and portraits share.
/// These tests fail when the storage is not running; start it with <c>scripts/test-storage.sh start</c>.
/// </summary>
[Collection(StorageCollection.Name)]
public sealed class S3CoverStorageAdapterTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rule_3_creates_the_missing_bucket_and_stores_each_image_under_its_key_as_webp()
    {
        await TestStorage.RemoveBucketAsync();
        using var adapter = TestStorage.Adapter();
        var title = CoverBytes.Title(4101);
        var standard = CoverBytes.Image(ImageSize.Standard, 204_800, fill: 1);
        var thumbnail = CoverBytes.Image(ImageSize.Thumbnail, 20_480, fill: 2);

        Assert.Equal(FileWriteOutcome.Succeeded, await adapter.StoreAsync(title, standard.Size, standard.Content, Token));
        Assert.Equal(FileWriteOutcome.Succeeded, await adapter.StoreAsync(title, thumbnail.Size, thumbnail.Content, Token));

        using var client = TestStorage.Client();
        foreach (var (key, image) in new[] { ("cover/4101-standard.webp", standard), ("cover/4101-thumbnail.webp", thumbnail) })
        {
            using var stored = await client.GetObjectAsync("catalogue", key, Token);
            using var buffer = new MemoryStream();
            await stored.ResponseStream.CopyToAsync(buffer, Token);
            Assert.Equal("image/webp", stored.Headers.ContentType);
            Assert.Equal(image.Content.ToArray(), buffer.ToArray());
        }
    }

    [Fact]
    public async Task Rule_5_reads_each_image_with_its_bytes_unchanged()
    {
        using var adapter = TestStorage.Adapter();
        var title = CoverBytes.Title(4102);
        var standard = CoverBytes.Image(ImageSize.Standard, 150_000, fill: 3);
        var thumbnail = CoverBytes.Image(ImageSize.Thumbnail, 9_000, fill: 4);
        await adapter.StoreAsync(title, standard.Size, standard.Content, Token);
        await adapter.StoreAsync(title, thumbnail.Size, thumbnail.Content, Token);

        var readStandard = await adapter.ReadAsync(title, ImageSize.Standard, Token);
        var readThumbnail = await adapter.ReadAsync(title, ImageSize.Thumbnail, Token);

        Assert.Equal(FileReadOutcome.Found, readStandard.Outcome);
        Assert.Equal(standard.Content.ToArray(), readStandard.Content.ToArray());
        Assert.Equal(FileReadOutcome.Found, readThumbnail.Outcome);
        Assert.Equal(thumbnail.Content.ToArray(), readThumbnail.Content.ToArray());
    }

    [Fact]
    public async Task Rule_4_deletes_one_image_and_leaves_the_other()
    {
        using var adapter = TestStorage.Adapter();
        var title = CoverBytes.Title(4106);
        var standard = CoverBytes.Image(ImageSize.Standard, 1_000, fill: 7);
        var thumbnail = CoverBytes.Image(ImageSize.Thumbnail, 100, fill: 8);
        await adapter.StoreAsync(title, standard.Size, standard.Content, Token);
        await adapter.StoreAsync(title, thumbnail.Size, thumbnail.Content, Token);

        Assert.Equal(FileWriteOutcome.Succeeded, await adapter.DeleteAsync(title, ImageSize.Standard, Token));

        Assert.Equal(FileReadOutcome.NotFound, (await adapter.ReadAsync(title, ImageSize.Standard, Token)).Outcome);
        Assert.Equal(FileReadOutcome.Found, (await adapter.ReadAsync(title, ImageSize.Thumbnail, Token)).Outcome);
    }

    [Fact]
    public void Rule_3_names_each_key_after_the_title_and_the_size()
    {
        using var adapter = TestStorage.Adapter();
        var title = CoverBytes.Title(2147483647);

        Assert.Equal("cover/2147483647-standard.webp", adapter.KeyOf(title, ImageSize.Standard));
        Assert.Equal("cover/2147483647-thumbnail.webp", adapter.KeyOf(title, ImageSize.Thumbnail));
    }
}
