using Amazon.Runtime;
using Amazon.S3;
using Minioasis.Files.Shared.Options;

namespace Minioasis.Files.Shared.Clients;

/// <summary>
/// Creates the S3 client for the storage from validated settings.
/// </summary>
internal static class StorageClientFactory
{
    /// <summary>
    /// Path-style addresses, because the storage serves every bucket under one address. The SDK repeats no call
    /// (<see cref="ClientConfig.MaxErrorRetry"/> is 0), so that each storage call is one request under its own
    /// deadline, and staff repeat a failed action with "Try again" (brief 012, part 2, step 5). Checksums are sent
    /// and checked only where S3 requires them, which S3-compatible servers support more widely than the SDK's
    /// default.
    /// </summary>
    /// <param name="httpClientFactory">Only for tests: the HTTP connection that the client uses.</param>
    public static AmazonS3Client Create(StorageOptions options, HttpClientFactory? httpClientFactory = null)
    {
        ArgumentNullException.ThrowIfNull(options);

        var config = new AmazonS3Config
        {
            ServiceURL = options.Url,
            ForcePathStyle = true,
            AuthenticationRegion = StorageOptions.Region,
            MaxErrorRetry = 0,
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        };
        if (httpClientFactory is not null)
        {
            config.HttpClientFactory = httpClientFactory;
        }

        return new AmazonS3Client(new BasicAWSCredentials(options.AccessKeyId, options.SecretAccessKey), config);
    }
}
