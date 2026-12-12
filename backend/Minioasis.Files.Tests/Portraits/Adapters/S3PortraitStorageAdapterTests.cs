using Minioasis.Application.Portraits.Models;
using Minioasis.Application.Portraits.Outcomes;
using Minioasis.Files.Portraits.Adapters;
using Minioasis.Files.Tests.Shared.TestDoubles;
using Xunit;

namespace Minioasis.Files.Tests.Portraits.Adapters;

/// <summary>
/// The portrait adapter against the real throwaway storage (brief 012, decision 9). These tests fail when the storage
/// is not running; start it with <c>scripts/test-storage.sh start</c>.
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
        var standard = PortraitBytes.Image(PortraitSize.Standard, 102_400, fill: 1);
        var thumbnail = PortraitBytes.Image(PortraitSize.Thumbnail, 10_240, fill: 2);

        Assert.Equal(PortraitWriteOutcome.Succeeded, await adapter.StoreAsync(patron, standard, Token));
        Assert.Equal(PortraitWriteOutcome.Succeeded, await adapter.StoreAsync(patron, thumbnail, Token));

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

        await adapter.StoreAsync(patron, PortraitBytes.Image(PortraitSize.Standard, 100, fill: 3), Token);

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
        var standard = PortraitBytes.Image(PortraitSize.Standard, 60_000, fill: 4);
        var thumbnail = PortraitBytes.Image(PortraitSize.Thumbnail, 4_000, fill: 5);
        await adapter.StoreAsync(patron, standard, Token);
        await adapter.StoreAsync(patron, thumbnail, Token);

        var readStandard = await adapter.ReadAsync(patron, PortraitSize.Standard, Token);
        var readThumbnail = await adapter.ReadAsync(patron, PortraitSize.Thumbnail, Token);

        Assert.Equal(PortraitReadOutcome.Found, readStandard.Outcome);
        Assert.Equal(standard.Content.ToArray(), readStandard.Content.ToArray());
        Assert.Equal(PortraitReadOutcome.Found, readThumbnail.Outcome);
        Assert.Equal(thumbnail.Content.ToArray(), readThumbnail.Content.ToArray());
    }

    [Fact]
    public async Task Rule_3_replaces_an_earlier_image_of_the_same_size()
    {
        using var adapter = TestStorage.PortraitAdapter();
        var patron = PortraitBytes.Patron(5104);
        var replacement = PortraitBytes.Image(PortraitSize.Standard, 500, fill: 7);
        await adapter.StoreAsync(patron, PortraitBytes.Image(PortraitSize.Standard, 90_000, fill: 6), Token);

        Assert.Equal(PortraitWriteOutcome.Succeeded, await adapter.StoreAsync(patron, replacement, Token));

        var read = await adapter.ReadAsync(patron, PortraitSize.Standard, Token);
        Assert.Equal(replacement.Content.ToArray(), read.Content.ToArray());
    }

    [Fact]
    public async Task Rule_3_counts_a_bucket_that_already_exists_as_created()
    {
        using var adapter = TestStorage.PortraitAdapter();
        await adapter.CreateBucketAsync(Token);

        await adapter.CreateBucketAsync(Token);
    }

    [Fact]
    public async Task Reports_an_image_that_was_never_stored_as_not_found()
    {
        await TestStorage.EnsurePortraitBucketAsync();
        using var adapter = TestStorage.PortraitAdapter();

        var read = await adapter.ReadAsync(PortraitBytes.Patron(5105), PortraitSize.Thumbnail, Token);

        Assert.Equal(PortraitReadOutcome.NotFound, read.Outcome);
        Assert.True(read.Content.IsEmpty);
    }

    [Fact]
    public async Task Rule_4_reports_not_found_when_the_bucket_does_not_exist_yet()
    {
        await TestStorage.RemoveBucketAsync(Bucket);
        using var adapter = TestStorage.PortraitAdapter();

        var read = await adapter.ReadAsync(PortraitBytes.Patron(5106), PortraitSize.Standard, Token);

        Assert.Equal(PortraitReadOutcome.NotFound, read.Outcome);
    }

    [Fact]
    public async Task Rule_4_deletes_one_image_and_leaves_the_other()
    {
        using var adapter = TestStorage.PortraitAdapter();
        var patron = PortraitBytes.Patron(5107);
        await adapter.StoreAsync(patron, PortraitBytes.Image(PortraitSize.Standard, 1_000, fill: 8), Token);
        await adapter.StoreAsync(patron, PortraitBytes.Image(PortraitSize.Thumbnail, 100, fill: 9), Token);

        Assert.Equal(PortraitWriteOutcome.Succeeded, await adapter.DeleteAsync(patron, PortraitSize.Standard, Token));

        Assert.Equal(PortraitReadOutcome.NotFound, (await adapter.ReadAsync(patron, PortraitSize.Standard, Token)).Outcome);
        Assert.Equal(PortraitReadOutcome.Found, (await adapter.ReadAsync(patron, PortraitSize.Thumbnail, Token)).Outcome);
    }

    [Fact]
    public async Task Rule_4_deletes_an_image_that_does_not_exist_successfully()
    {
        await TestStorage.EnsurePortraitBucketAsync();
        using var adapter = TestStorage.PortraitAdapter();

        Assert.Equal(
            PortraitWriteOutcome.Succeeded,
            await adapter.DeleteAsync(PortraitBytes.Patron(5108), PortraitSize.Standard, Token));
    }

    [Fact]
    public async Task Rule_4_deletes_successfully_when_the_bucket_does_not_exist_yet()
    {
        await TestStorage.RemoveBucketAsync(Bucket);
        using var adapter = TestStorage.PortraitAdapter();

        Assert.Equal(
            PortraitWriteOutcome.Succeeded,
            await adapter.DeleteAsync(PortraitBytes.Patron(5109), PortraitSize.Thumbnail, Token));
    }

    [Theory]
    [InlineData(TestStorage.AccessKeyId, "a-wrong-secret-for-the-test")]
    [InlineData("a-wrong-key-id-for-the-test", TestStorage.SecretAccessKey)]
    public async Task Reports_rejected_credentials_as_an_authentication_failure_for_every_call(string accessKeyId, string secret)
    {
        await TestStorage.EnsurePortraitBucketAsync();
        using var adapter = TestStorage.PortraitAdapter(TestStorage.Options(accessKeyId: accessKeyId, secretAccessKey: secret));
        var patron = PortraitBytes.Patron(5110);

        Assert.Equal(
            PortraitWriteOutcome.AuthenticationFailed,
            await adapter.StoreAsync(patron, PortraitBytes.Image(PortraitSize.Standard, 100, fill: 10), Token));
        Assert.Equal(
            PortraitReadOutcome.AuthenticationFailed,
            (await adapter.ReadAsync(patron, PortraitSize.Standard, Token)).Outcome);
        Assert.Equal(
            PortraitWriteOutcome.AuthenticationFailed,
            await adapter.DeleteAsync(patron, PortraitSize.Standard, Token));
    }

    [Fact]
    public async Task Reports_an_error_answer_of_the_storage_as_unavailable_for_every_call()
    {
        // The storage answers 404 with the error code "NotFound" to an address outside its S3 endpoint: an error
        // answer that is neither a rejection of the credentials nor a missing image or bucket. The cover adapter's
        // tests show that answer.
        using var adapter = TestStorage.PortraitAdapter(TestStorage.Options(url: "http://127.0.0.1:5101/not-s3"));
        var patron = PortraitBytes.Patron(5111);

        Assert.Equal(
            PortraitWriteOutcome.Unavailable,
            await adapter.StoreAsync(patron, PortraitBytes.Image(PortraitSize.Standard, 100, fill: 11), Token));
        Assert.Equal(PortraitReadOutcome.Unavailable, (await adapter.ReadAsync(patron, PortraitSize.Standard, Token)).Outcome);
        Assert.Equal(PortraitWriteOutcome.Unavailable, await adapter.DeleteAsync(patron, PortraitSize.Standard, Token));
    }

    [Fact]
    public async Task Reports_a_storage_that_cannot_be_reached_as_unavailable_for_every_call()
    {
        // Nothing listens on port 1 of the machine, so the connection is refused.
        using var adapter = TestStorage.PortraitAdapter(TestStorage.Options(url: "http://127.0.0.1:1/s3"));
        var patron = PortraitBytes.Patron(5112);

        Assert.Equal(
            PortraitWriteOutcome.Unavailable,
            await adapter.StoreAsync(patron, PortraitBytes.Image(PortraitSize.Standard, 100, fill: 12), Token));
        Assert.Equal(PortraitReadOutcome.Unavailable, (await adapter.ReadAsync(patron, PortraitSize.Standard, Token)).Outcome);
        Assert.Equal(PortraitWriteOutcome.Unavailable, await adapter.DeleteAsync(patron, PortraitSize.Standard, Token));
    }

    [Fact]
    public async Task No_log_entry_holds_a_credential_the_patron_number_or_the_bytes_of_a_portrait()
    {
        const string secret = "a-wrong-secret-that-must-not-be-logged";
        var logs = new CapturingLoggerProvider();
        var image = PortraitBytes.Image(PortraitSize.Standard, 64, fill: 0x41);
        var patron = PortraitBytes.Patron(987654321);
        using (var rejected = TestStorage.PortraitAdapter(TestStorage.Options(secretAccessKey: secret), logs: logs))
        {
            await rejected.StoreAsync(patron, image, Token);
            await rejected.ReadAsync(patron, PortraitSize.Standard, Token);
            await rejected.DeleteAsync(patron, PortraitSize.Standard, Token);
        }

        using (var unreachable = TestStorage.PortraitAdapter(TestStorage.Options(url: "http://127.0.0.1:1/s3"), logs: logs))
        {
            await unreachable.StoreAsync(patron, image, Token);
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

    [Theory]
    [InlineData("store")]
    [InlineData("read")]
    [InlineData("delete")]
    public async Task Lets_the_callers_cancellation_travel_up_as_a_cancellation(string call)
    {
        using var adapter = TestStorage.PortraitAdapter();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var patron = PortraitBytes.Patron(5113);

        Func<Task> action = call switch
        {
            "store" => () => adapter.StoreAsync(patron, PortraitBytes.Image(PortraitSize.Standard, 100, fill: 13), cancelled.Token),
            "read" => () => adapter.ReadAsync(patron, PortraitSize.Standard, cancelled.Token),
            _ => () => adapter.DeleteAsync(patron, PortraitSize.Standard, cancelled.Token),
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(action);
    }

    [Fact]
    public void Rule_3_names_each_key_after_the_patron_number_and_the_size()
    {
        var patron = PortraitBytes.Patron(2147483647);

        Assert.Equal("portrait/2147483647-standard.webp", S3PortraitStorageAdapter.KeyOf(patron, PortraitSize.Standard));
        Assert.Equal("portrait/2147483647-thumbnail.webp", S3PortraitStorageAdapter.KeyOf(patron, PortraitSize.Thumbnail));
    }
}
