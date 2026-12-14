using Amazon.S3;
using Minioasis.Application.Shared.Files;
using Minioasis.Files.Shared.Clients;
using Minioasis.Files.Tests.Shared.TestDoubles;
using System.Net;
using Xunit;

namespace Minioasis.Files.Tests.Shared.Storage;

/// <summary>
/// The file layer, which the cover adapter and the portrait adapter share, against the real throwaway storage (brief
/// 012, decision 9). The rule numbers are those of brief 012, part 3, rules 3 to 5; brief 018, rules 3 and 4, reuse
/// them for portraits. These tests fail when the storage is not running; start it with
/// <c>scripts/test-storage.sh start</c>.
/// </summary>
[Collection(StorageCollection.Name)]
public sealed class FileStorageTests
{
    private const string Bucket = TestFileStorage.BucketName;
    private const string ContentType = "text/plain";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rule_3_creates_the_missing_bucket_and_stores_the_file_under_its_key_with_its_content_type()
    {
        await TestStorage.RemoveBucketAsync(Bucket);
        using var storage = TestStorage.FileStorage();
        var content = Bytes(204_800, fill: 1);

        Assert.Equal(FileWriteOutcome.Succeeded, await storage.PutFileAsync("folder/4101.txt", content, ContentType, Token));

        using var client = TestStorage.Client();
        using var stored = await client.GetObjectAsync(Bucket, "folder/4101.txt", Token);
        using var buffer = new MemoryStream();
        await stored.ResponseStream.CopyToAsync(buffer, Token);
        Assert.Equal(ContentType, stored.Headers.ContentType);
        Assert.Equal(content, buffer.ToArray());
    }

    [Fact]
    public async Task Rule_5_reads_a_file_with_its_bytes_unchanged()
    {
        using var storage = TestStorage.FileStorage();
        var content = Bytes(150_000, fill: 3);
        await storage.PutFileAsync("folder/4102.txt", content, ContentType, Token);

        var read = await storage.GetFileAsync("folder/4102.txt", Token);

        Assert.Equal(FileReadOutcome.Found, read.Outcome);
        Assert.Equal(content, read.Content.ToArray());
    }

    [Fact]
    public async Task Rule_3_replaces_an_earlier_file_under_the_same_key()
    {
        using var storage = TestStorage.FileStorage();
        var replacement = Bytes(500, fill: 6);
        await storage.PutFileAsync("folder/4103.txt", Bytes(90_000, fill: 5), ContentType, Token);

        Assert.Equal(FileWriteOutcome.Succeeded, await storage.PutFileAsync("folder/4103.txt", replacement, ContentType, Token));

        var read = await storage.GetFileAsync("folder/4103.txt", Token);
        Assert.Equal(replacement, read.Content.ToArray());
    }

    [Fact]
    public async Task Rule_3_counts_a_bucket_that_already_exists_as_created()
    {
        using var storage = TestStorage.FileStorage();
        await storage.CreateBucketAsync(Token);

        await storage.CreateBucketAsync(Token);
    }

    [Fact]
    public async Task Reports_a_file_that_was_never_stored_as_not_found()
    {
        await TestStorage.EnsureFileBucketAsync();
        using var storage = TestStorage.FileStorage();

        var read = await storage.GetFileAsync("folder/4104.txt", Token);

        Assert.Equal(FileReadOutcome.NotFound, read.Outcome);
        Assert.True(read.Content.IsEmpty);
    }

    [Fact]
    public async Task Rule_4_reports_not_found_when_the_bucket_does_not_exist_yet()
    {
        await TestStorage.RemoveBucketAsync(Bucket);
        using var storage = TestStorage.FileStorage();

        var read = await storage.GetFileAsync("folder/4105.txt", Token);

        Assert.Equal(FileReadOutcome.NotFound, read.Outcome);
    }

    [Fact]
    public async Task Rule_4_deletes_one_file_and_leaves_the_others()
    {
        using var storage = TestStorage.FileStorage();
        await storage.PutFileAsync("folder/4106-a.txt", Bytes(1_000, fill: 7), ContentType, Token);
        await storage.PutFileAsync("folder/4106-b.txt", Bytes(100, fill: 8), ContentType, Token);

        Assert.Equal(FileWriteOutcome.Succeeded, await storage.DeleteFileAsync("folder/4106-a.txt", Token));

        Assert.Equal(FileReadOutcome.NotFound, (await storage.GetFileAsync("folder/4106-a.txt", Token)).Outcome);
        Assert.Equal(FileReadOutcome.Found, (await storage.GetFileAsync("folder/4106-b.txt", Token)).Outcome);
    }

    [Fact]
    public async Task Rule_4_deletes_a_file_that_does_not_exist_successfully()
    {
        await TestStorage.EnsureFileBucketAsync();
        using var storage = TestStorage.FileStorage();

        Assert.Equal(FileWriteOutcome.Succeeded, await storage.DeleteFileAsync("folder/4107.txt", Token));
    }

    [Fact]
    public async Task Rule_4_deletes_successfully_when_the_bucket_does_not_exist_yet()
    {
        await TestStorage.RemoveBucketAsync(Bucket);
        using var storage = TestStorage.FileStorage();

        Assert.Equal(FileWriteOutcome.Succeeded, await storage.DeleteFileAsync("folder/4108.txt", Token));
    }

    [Theory]
    [InlineData(TestStorage.AccessKeyId, "a-wrong-secret-for-the-test")]
    [InlineData("a-wrong-key-id-for-the-test", TestStorage.SecretAccessKey)]
    public async Task Reports_rejected_credentials_as_an_authentication_failure_for_every_call(string accessKeyId, string secret)
    {
        await TestStorage.EnsureFileBucketAsync();
        using var storage = TestStorage.FileStorage(TestStorage.Options(accessKeyId: accessKeyId, secretAccessKey: secret));
        const string key = "folder/4109.txt";

        Assert.Equal(FileWriteOutcome.AuthenticationFailed, await storage.PutFileAsync(key, Bytes(100, fill: 9), ContentType, Token));
        Assert.Equal(FileReadOutcome.AuthenticationFailed, (await storage.GetFileAsync(key, Token)).Outcome);
        Assert.Equal(FileWriteOutcome.AuthenticationFailed, await storage.DeleteFileAsync(key, Token));
    }

    [Fact]
    public async Task Reports_an_error_answer_of_the_storage_as_unavailable_for_every_call()
    {
        // The storage answers 404 with the error code "NotFound" to an address outside its S3 endpoint: an error
        // answer that is neither a rejection of the credentials nor a missing file or bucket.
        var options = TestStorage.Options(url: "http://127.0.0.1:5101/not-s3");
        using (var client = StorageClientFactory.Create(options))
        {
            var answer = await Assert.ThrowsAsync<AmazonS3Exception>(() => client.GetObjectAsync(Bucket, "folder/4110.txt", Token));
            Assert.Equal((HttpStatusCode.NotFound, "NotFound"), (answer.StatusCode, answer.ErrorCode));
        }

        using var storage = TestStorage.FileStorage(options);
        const string key = "folder/4110.txt";

        Assert.Equal(FileWriteOutcome.Unavailable, await storage.PutFileAsync(key, Bytes(100, fill: 10), ContentType, Token));
        Assert.Equal(FileReadOutcome.Unavailable, (await storage.GetFileAsync(key, Token)).Outcome);
        Assert.Equal(FileWriteOutcome.Unavailable, await storage.DeleteFileAsync(key, Token));
    }

    [Fact]
    public async Task Reports_a_storage_that_cannot_be_reached_as_unavailable_for_every_call()
    {
        // Nothing listens on port 1 of the machine, so the connection is refused.
        using var storage = TestStorage.FileStorage(TestStorage.Options(url: "http://127.0.0.1:1/s3"));
        const string key = "folder/4111.txt";

        Assert.Equal(FileWriteOutcome.Unavailable, await storage.PutFileAsync(key, Bytes(100, fill: 11), ContentType, Token));
        Assert.Equal(FileReadOutcome.Unavailable, (await storage.GetFileAsync(key, Token)).Outcome);
        Assert.Equal(FileWriteOutcome.Unavailable, await storage.DeleteFileAsync(key, Token));
    }

    [Fact]
    public async Task No_log_entry_holds_a_credential_the_key_or_the_bytes_of_a_file()
    {
        const string secret = "a-wrong-secret-that-must-not-be-logged";
        const string key = "folder/987654321-standard.webp";
        var logs = new CapturingLoggerProvider();
        var content = Bytes(64, fill: 0x41);
        using (var rejected = TestStorage.FileStorage(TestStorage.Options(secretAccessKey: secret), logs: logs))
        {
            await rejected.PutFileAsync(key, content, ContentType, Token);
            await rejected.GetFileAsync(key, Token);
            await rejected.DeleteFileAsync(key, Token);
        }

        using (var unreachable = TestStorage.FileStorage(TestStorage.Options(url: "http://127.0.0.1:1/s3"), logs: logs))
        {
            await unreachable.PutFileAsync(key, content, ContentType, Token);
        }

        Assert.NotEmpty(logs.Entries);
        var contentText = System.Text.Encoding.ASCII.GetString(content);
        Assert.All(logs.Entries, entry =>
        {
            Assert.DoesNotContain(secret, entry.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain(TestStorage.SecretAccessKey, entry.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain(TestStorage.AccessKeyId, entry.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain(contentText, entry.AllText, StringComparison.Ordinal);
            Assert.DoesNotContain("987654321", entry.AllText, StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData("store")]
    [InlineData("read")]
    [InlineData("delete")]
    public async Task Lets_the_callers_cancellation_travel_up_as_a_cancellation(string call)
    {
        using var storage = TestStorage.FileStorage();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        const string key = "folder/4113.txt";

        Func<Task> action = call switch
        {
            "store" => () => storage.PutFileAsync(key, Bytes(100, fill: 12), ContentType, cancelled.Token),
            "read" => () => storage.GetFileAsync(key, cancelled.Token),
            _ => () => storage.DeleteFileAsync(key, cancelled.Token),
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(action);
    }

    private static byte[] Bytes(int length, byte fill) =>
        Enumerable.Range(0, length).Select(index => (byte)(fill + index)).ToArray();
}
