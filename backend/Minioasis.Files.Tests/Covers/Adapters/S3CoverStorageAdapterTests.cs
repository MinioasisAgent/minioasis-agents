using Amazon.S3;
using Minioasis.Application.Covers.Models;
using Minioasis.Application.Covers.Outcomes;
using Minioasis.Files.Covers.Adapters;
using Minioasis.Files.Shared.Clients;
using Minioasis.Files.Tests.Shared.TestDoubles;
using System.Net;
using Xunit;

namespace Minioasis.Files.Tests.Covers.Adapters;

/// <summary>
/// The adapter against the real throwaway storage (brief 012, decision 9). These tests fail when the storage is not
/// running; start it with <c>scripts/test-storage.sh start</c>.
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
        var standard = CoverBytes.Image(CoverSize.Standard, 204_800, fill: 1);
        var thumbnail = CoverBytes.Image(CoverSize.Thumbnail, 20_480, fill: 2);

        Assert.Equal(CoverWriteOutcome.Succeeded, await adapter.StoreAsync(title, standard, Token));
        Assert.Equal(CoverWriteOutcome.Succeeded, await adapter.StoreAsync(title, thumbnail, Token));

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
        var standard = CoverBytes.Image(CoverSize.Standard, 150_000, fill: 3);
        var thumbnail = CoverBytes.Image(CoverSize.Thumbnail, 9_000, fill: 4);
        await adapter.StoreAsync(title, standard, Token);
        await adapter.StoreAsync(title, thumbnail, Token);

        var readStandard = await adapter.ReadAsync(title, CoverSize.Standard, Token);
        var readThumbnail = await adapter.ReadAsync(title, CoverSize.Thumbnail, Token);

        Assert.Equal(CoverReadOutcome.Found, readStandard.Outcome);
        Assert.Equal(standard.Content.ToArray(), readStandard.Content.ToArray());
        Assert.Equal(CoverReadOutcome.Found, readThumbnail.Outcome);
        Assert.Equal(thumbnail.Content.ToArray(), readThumbnail.Content.ToArray());
    }

    [Fact]
    public async Task Rule_3_replaces_an_earlier_image_of_the_same_size()
    {
        using var adapter = TestStorage.Adapter();
        var title = CoverBytes.Title(4103);
        var replacement = CoverBytes.Image(CoverSize.Standard, 500, fill: 6);
        await adapter.StoreAsync(title, CoverBytes.Image(CoverSize.Standard, 90_000, fill: 5), Token);

        Assert.Equal(CoverWriteOutcome.Succeeded, await adapter.StoreAsync(title, replacement, Token));

        var read = await adapter.ReadAsync(title, CoverSize.Standard, Token);
        Assert.Equal(replacement.Content.ToArray(), read.Content.ToArray());
    }

    [Fact]
    public async Task Rule_3_counts_a_bucket_that_already_exists_as_created()
    {
        using var adapter = TestStorage.Adapter();
        await adapter.CreateBucketAsync(Token);

        await adapter.CreateBucketAsync(Token);
    }

    [Fact]
    public async Task Reports_an_image_that_was_never_stored_as_not_found()
    {
        await TestStorage.EnsureBucketAsync();
        using var adapter = TestStorage.Adapter();

        var read = await adapter.ReadAsync(CoverBytes.Title(4104), CoverSize.Thumbnail, Token);

        Assert.Equal(CoverReadOutcome.NotFound, read.Outcome);
        Assert.True(read.Content.IsEmpty);
    }

    [Fact]
    public async Task Rule_4_reports_not_found_when_the_bucket_does_not_exist_yet()
    {
        await TestStorage.RemoveBucketAsync();
        using var adapter = TestStorage.Adapter();

        var read = await adapter.ReadAsync(CoverBytes.Title(4105), CoverSize.Standard, Token);

        Assert.Equal(CoverReadOutcome.NotFound, read.Outcome);
    }

    [Fact]
    public async Task Rule_4_deletes_one_image_and_leaves_the_other()
    {
        using var adapter = TestStorage.Adapter();
        var title = CoverBytes.Title(4106);
        await adapter.StoreAsync(title, CoverBytes.Image(CoverSize.Standard, 1_000, fill: 7), Token);
        await adapter.StoreAsync(title, CoverBytes.Image(CoverSize.Thumbnail, 100, fill: 8), Token);

        Assert.Equal(CoverWriteOutcome.Succeeded, await adapter.DeleteAsync(title, CoverSize.Standard, Token));

        Assert.Equal(CoverReadOutcome.NotFound, (await adapter.ReadAsync(title, CoverSize.Standard, Token)).Outcome);
        Assert.Equal(CoverReadOutcome.Found, (await adapter.ReadAsync(title, CoverSize.Thumbnail, Token)).Outcome);
    }

    [Fact]
    public async Task Rule_4_deletes_an_image_that_does_not_exist_successfully()
    {
        await TestStorage.EnsureBucketAsync();
        using var adapter = TestStorage.Adapter();

        Assert.Equal(
            CoverWriteOutcome.Succeeded,
            await adapter.DeleteAsync(CoverBytes.Title(4107), CoverSize.Standard, Token));
    }

    [Fact]
    public async Task Rule_4_deletes_successfully_when_the_bucket_does_not_exist_yet()
    {
        await TestStorage.RemoveBucketAsync();
        using var adapter = TestStorage.Adapter();

        Assert.Equal(
            CoverWriteOutcome.Succeeded,
            await adapter.DeleteAsync(CoverBytes.Title(4108), CoverSize.Thumbnail, Token));
    }

    [Theory]
    [InlineData(TestStorage.AccessKeyId, "a-wrong-secret-for-the-test")]
    [InlineData("a-wrong-key-id-for-the-test", TestStorage.SecretAccessKey)]
    public async Task Reports_rejected_credentials_as_an_authentication_failure_for_every_call(string accessKeyId, string secret)
    {
        await TestStorage.EnsureBucketAsync();
        using var adapter = TestStorage.Adapter(TestStorage.Options(accessKeyId: accessKeyId, secretAccessKey: secret));
        var title = CoverBytes.Title(4109);

        Assert.Equal(
            CoverWriteOutcome.AuthenticationFailed,
            await adapter.StoreAsync(title, CoverBytes.Image(CoverSize.Standard, 100, fill: 9), Token));
        Assert.Equal(
            CoverReadOutcome.AuthenticationFailed,
            (await adapter.ReadAsync(title, CoverSize.Standard, Token)).Outcome);
        Assert.Equal(
            CoverWriteOutcome.AuthenticationFailed,
            await adapter.DeleteAsync(title, CoverSize.Standard, Token));
    }

    [Fact]
    public async Task Reports_an_error_answer_of_the_storage_as_unavailable_for_every_call()
    {
        // The storage answers 404 with the error code "NotFound" to an address outside its S3 endpoint: an error
        // answer that is neither a rejection of the credentials nor a missing image or bucket.
        var options = TestStorage.Options(url: "http://127.0.0.1:5101/not-s3");
        using (var client = StorageClientFactory.Create(options))
        {
            var answer = await Assert.ThrowsAsync<AmazonS3Exception>(() => client.GetObjectAsync("catalogue", "cover/4110-standard.webp", Token));
            Assert.Equal((HttpStatusCode.NotFound, "NotFound"), (answer.StatusCode, answer.ErrorCode));
        }

        using var adapter = TestStorage.Adapter(options);
        var title = CoverBytes.Title(4110);

        Assert.Equal(
            CoverWriteOutcome.Unavailable,
            await adapter.StoreAsync(title, CoverBytes.Image(CoverSize.Standard, 100, fill: 10), Token));
        Assert.Equal(CoverReadOutcome.Unavailable, (await adapter.ReadAsync(title, CoverSize.Standard, Token)).Outcome);
        Assert.Equal(CoverWriteOutcome.Unavailable, await adapter.DeleteAsync(title, CoverSize.Standard, Token));
    }

    [Fact]
    public async Task Reports_a_storage_that_cannot_be_reached_as_unavailable_for_every_call()
    {
        // Nothing listens on port 1 of the machine, so the connection is refused.
        using var adapter = TestStorage.Adapter(TestStorage.Options(url: "http://127.0.0.1:1/s3"));
        var title = CoverBytes.Title(4111);

        Assert.Equal(
            CoverWriteOutcome.Unavailable,
            await adapter.StoreAsync(title, CoverBytes.Image(CoverSize.Standard, 100, fill: 11), Token));
        Assert.Equal(CoverReadOutcome.Unavailable, (await adapter.ReadAsync(title, CoverSize.Standard, Token)).Outcome);
        Assert.Equal(CoverWriteOutcome.Unavailable, await adapter.DeleteAsync(title, CoverSize.Standard, Token));
    }

    [Fact]
    public async Task No_log_entry_holds_a_credential_or_the_bytes_of_a_photo()
    {
        const string secret = "a-wrong-secret-that-must-not-be-logged";
        var logs = new CapturingLoggerProvider();
        var image = CoverBytes.Image(CoverSize.Standard, 64, fill: 0x41);
        var title = CoverBytes.Title(4112);
        using (var rejected = TestStorage.Adapter(TestStorage.Options(secretAccessKey: secret), logs: logs))
        {
            await rejected.StoreAsync(title, image, Token);
            await rejected.ReadAsync(title, CoverSize.Standard, Token);
            await rejected.DeleteAsync(title, CoverSize.Standard, Token);
        }

        using (var unreachable = TestStorage.Adapter(TestStorage.Options(url: "http://127.0.0.1:1/s3"), logs: logs))
        {
            await unreachable.StoreAsync(title, image, Token);
        }

        Assert.NotEmpty(logs.Entries);
        var photoText = System.Text.Encoding.ASCII.GetString(image.Content.Span[12..]);
        Assert.All(logs.Entries, entry =>
        {
            Assert.DoesNotContain(secret, entry.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain(TestStorage.SecretAccessKey, entry.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain(TestStorage.AccessKeyId, entry.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain(photoText, entry.AllText, StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData("store")]
    [InlineData("read")]
    [InlineData("delete")]
    public async Task Lets_the_callers_cancellation_travel_up_as_a_cancellation(string call)
    {
        using var adapter = TestStorage.Adapter();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var title = CoverBytes.Title(4113);

        Func<Task> action = call switch
        {
            "store" => () => adapter.StoreAsync(title, CoverBytes.Image(CoverSize.Standard, 100, fill: 12), cancelled.Token),
            "read" => () => adapter.ReadAsync(title, CoverSize.Standard, cancelled.Token),
            _ => () => adapter.DeleteAsync(title, CoverSize.Standard, cancelled.Token),
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(action);
    }

    [Fact]
    public void Rule_3_names_each_key_after_the_title_and_the_size()
    {
        var title = CoverBytes.Title(2147483647);

        Assert.Equal("cover/2147483647-standard.webp", S3CoverStorageAdapter.KeyOf(title, CoverSize.Standard));
        Assert.Equal("cover/2147483647-thumbnail.webp", S3CoverStorageAdapter.KeyOf(title, CoverSize.Thumbnail));
    }
}
