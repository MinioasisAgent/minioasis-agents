using Minioasis.Application.Shared.Files;
using Minioasis.Application.Shared.Images;
using Minioasis.Files.Tests.Shared.TestDoubles;
using Xunit;

namespace Minioasis.Files.Tests.Portraits.Adapters;

/// <summary>
/// The portrait adapter's own part against the real throwaway storage (brief 012, decision 9): its bucket
/// <c>patrons</c>, its keys, the content type <c>image/webp</c>, and a log without the patron number.
/// <c>FileStorageTests</c> and <c>FileStorageConnectionTests</c> test the storage calls and their failures, which
/// covers and portraits share. These tests fail when the storage is not running; start it with
/// <c>scripts/test-storage.sh start</c>.
/// </summary>
[Collection(StorageCollection.Name)]
public sealed class S3PortraitStorageAdapterTests
{
    private const string Bucket = "patrons";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rule_3_creates_the_missing_bucket_patrons_and_stores_each_image_under_its_key_as_webp()
    {
        await TestStorage.RemoveBucketAsync(Bucket);
        using var adapter = TestStorage.PortraitAdapter();
        var patron = PortraitBytes.Patron(5101);
        var standard = PortraitBytes.Image(ImageSize.Standard, 102_400, fill: 1);
        var thumbnail = PortraitBytes.Image(ImageSize.Thumbnail, 10_240, fill: 2);

        Assert.Equal(FileWriteOutcome.Succeeded, await adapter.StoreAsync(patron, standard.Size, standard.Content, Token));
        Assert.Equal(FileWriteOutcome.Succeeded, await adapter.StoreAsync(patron, thumbnail.Size, thumbnail.Content, Token));

        using var client = TestStorage.Client();
        foreach (var (key, image) in new[] { ("portrait/5101-standard.webp", standard), ("portrait/5101-thumbnail.webp", thumbnail) })
        {
            using var stored = await client.GetObjectAsync(Bucket, key, Token);
            using var buffer = new MemoryStream();
            await stored.ResponseStream.CopyToAsync(buffer, Token);
            Assert.Equal("image/webp", stored.Headers.ContentType);
            Assert.Equal(image.Content.ToArray(), buffer.ToArray());
        }
    }

    [Fact]
    public async Task Rule_3_stores_nothing_in_the_bucket_of_covers()
    {
        await TestStorage.EnsureBucketAsync();
        using var adapter = TestStorage.PortraitAdapter();
        var patron = PortraitBytes.Patron(5102);
        var image = PortraitBytes.Image(ImageSize.Standard, 100, fill: 3);

        await adapter.StoreAsync(patron, image.Size, image.Content, Token);

        using var client = TestStorage.Client();
        var listing = await client.ListObjectsV2Async(
            new Amazon.S3.Model.ListObjectsV2Request { BucketName = "catalogue", Prefix = "portrait/" },
            Token);
        Assert.Empty(listing.S3Objects ?? []);
    }

    [Fact]
    public async Task Rule_4_reads_each_image_with_its_bytes_unchanged()
    {
        using var adapter = TestStorage.PortraitAdapter();
        var patron = PortraitBytes.Patron(5103);
        var standard = PortraitBytes.Image(ImageSize.Standard, 60_000, fill: 4);
        var thumbnail = PortraitBytes.Image(ImageSize.Thumbnail, 4_000, fill: 5);
        await adapter.StoreAsync(patron, standard.Size, standard.Content, Token);
        await adapter.StoreAsync(patron, thumbnail.Size, thumbnail.Content, Token);

        var readStandard = await adapter.ReadAsync(patron, ImageSize.Standard, Token);
        var readThumbnail = await adapter.ReadAsync(patron, ImageSize.Thumbnail, Token);

        Assert.Equal(FileReadOutcome.Found, readStandard.Outcome);
        Assert.Equal(standard.Content.ToArray(), readStandard.Content.ToArray());
        Assert.Equal(FileReadOutcome.Found, readThumbnail.Outcome);
        Assert.Equal(thumbnail.Content.ToArray(), readThumbnail.Content.ToArray());
    }

    [Fact]
    public async Task Rule_4_deletes_one_image_and_leaves_the_other()
    {
        using var adapter = TestStorage.PortraitAdapter();
        var patron = PortraitBytes.Patron(5107);
        var standard = PortraitBytes.Image(ImageSize.Standard, 1_000, fill: 8);
        var thumbnail = PortraitBytes.Image(ImageSize.Thumbnail, 100, fill: 9);
        await adapter.StoreAsync(patron, standard.Size, standard.Content, Token);
        await adapter.StoreAsync(patron, thumbnail.Size, thumbnail.Content, Token);

        Assert.Equal(FileWriteOutcome.Succeeded, await adapter.DeleteAsync(patron, ImageSize.Standard, Token));

        Assert.Equal(FileReadOutcome.NotFound, (await adapter.ReadAsync(patron, ImageSize.Standard, Token)).Outcome);
        Assert.Equal(FileReadOutcome.Found, (await adapter.ReadAsync(patron, ImageSize.Thumbnail, Token)).Outcome);
    }

    [Fact]
    public async Task No_log_entry_holds_a_credential_the_patron_number_or_the_bytes_of_a_portrait()
    {
        const string secret = "a-wrong-secret-that-must-not-be-logged";
        var logs = new CapturingLoggerProvider();
        var image = PortraitBytes.Image(ImageSize.Standard, 64, fill: 0x41);
        var patron = PortraitBytes.Patron(987654321);
        using (var rejected = TestStorage.PortraitAdapter(TestStorage.Options(secretAccessKey: secret), logs: logs))
        {
            await rejected.StoreAsync(patron, image.Size, image.Content, Token);
            await rejected.ReadAsync(patron, ImageSize.Standard, Token);
            await rejected.DeleteAsync(patron, ImageSize.Standard, Token);
        }

        using (var unreachable = TestStorage.PortraitAdapter(TestStorage.Options(url: "http://127.0.0.1:1/s3"), logs: logs))
        {
            await unreachable.StoreAsync(patron, image.Size, image.Content, Token);
        }

        Assert.NotEmpty(logs.Entries);
        var photoText = System.Text.Encoding.ASCII.GetString(image.Content.Span[12..]);
        Assert.All(logs.Entries, entry =>
        {
            Assert.DoesNotContain(secret, entry.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain(TestStorage.SecretAccessKey, entry.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain(TestStorage.AccessKeyId, entry.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain(photoText, entry.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain("987654321", entry.AllText, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void Rule_3_names_each_key_after_the_patron_number_and_the_size()
    {
        using var adapter = TestStorage.PortraitAdapter();
        var patron = PortraitBytes.Patron(2147483647);

        Assert.Equal("portrait/2147483647-standard.webp", adapter.KeyOf(patron, ImageSize.Standard));
        Assert.Equal("portrait/2147483647-thumbnail.webp", adapter.KeyOf(patron, ImageSize.Thumbnail));
    }
}
