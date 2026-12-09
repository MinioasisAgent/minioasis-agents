using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Logging;
using Minioasis.Files.Covers.Adapters;
using Minioasis.Files.Shared.Clients;
using Minioasis.Files.Shared.Options;
using Xunit;

namespace Minioasis.Files.Tests.Shared.TestDoubles;

/// <summary>
/// The throwaway storage that <c>scripts/test-storage.sh</c> starts for these tests (TS-004, TS-008). Its address and
/// credentials are the throwaway values of that script; they protect nothing. A test that needs the storage fails
/// when it is not running: no test skips itself (brief 012, decision 9).
/// </summary>
internal static class TestStorage
{
    public const string Url = "http://127.0.0.1:5101/s3";
    public const string AccessKeyId = "minioasis-test-storage-key-id";
    public const string SecretAccessKey = "minioasis-test-storage-secret-not-a-real-secret";

    public static StorageOptions Options(string url = Url, string accessKeyId = AccessKeyId, string secretAccessKey = SecretAccessKey) =>
        new()
        {
            Url = url,
            AccessKeyId = accessKeyId,
            SecretAccessKey = secretAccessKey
        };

    /// <summary>The adapter as the application creates it, with the given settings, clock, and connection.</summary>
    public static S3CoverStorageAdapter Adapter(
        StorageOptions? options = null,
        TimeProvider? timeProvider = null,
        ILoggerProvider? logs = null,
        HttpClientFactory? httpClientFactory = null)
    {
        var loggerFactory = LoggerFactory.Create(builder =>
        {
            if (logs is not null)
            {
                builder.AddProvider(logs);
            }
        });
        return new S3CoverStorageAdapter(
            StorageClientFactory.Create(options ?? Options(), httpClientFactory),
            timeProvider ?? TimeProvider.System,
            loggerFactory.CreateLogger<S3CoverStorageAdapter>());
    }

    /// <summary>A plain S3 client for the test's own checks of what the storage holds.</summary>
    public static AmazonS3Client Client() => StorageClientFactory.Create(Options());

    /// <summary>Deletes the bucket <c>catalogue</c> and everything in it, so that the next call finds no bucket.</summary>
    public static async Task RemoveBucketAsync()
    {
        using var client = Client();
        var token = TestContext.Current.CancellationToken;
        try
        {
            var listing = await client.ListObjectsV2Async(
                new ListObjectsV2Request { BucketName = S3CoverStorageAdapter.BucketName },
                token);
            foreach (var entry in listing.S3Objects ?? [])
            {
                await client.DeleteObjectAsync(S3CoverStorageAdapter.BucketName, entry.Key, token);
            }

            await client.DeleteBucketAsync(S3CoverStorageAdapter.BucketName, token);
        }
        catch (AmazonS3Exception exception) when (exception.ErrorCode == "NoSuchBucket")
        {
        }
    }

    /// <summary>Creates the bucket <c>catalogue</c> if it does not exist yet.</summary>
    public static async Task EnsureBucketAsync()
    {
        using var adapter = Adapter();
        await adapter.CreateBucketAsync(TestContext.Current.CancellationToken);
    }
}
