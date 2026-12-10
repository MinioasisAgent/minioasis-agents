using Amazon.S3;
using Microsoft.Extensions.Logging;
using Minioasis.Application.Covers.Abstractions;
using Minioasis.Application.Covers.Models;
using Minioasis.Application.Covers.Outcomes;
using Minioasis.Application.Covers.Results;
using Minioasis.Application.Titles.Models;
using Minioasis.Files.Shared.Storage;

namespace Minioasis.Files.Covers.Adapters;

/// <summary>
/// Stores, reads, and deletes the images of a cover in the bucket <c>catalogue</c> of the storage, over S3 (brief 012,
/// rules 3 and 4). <see cref="S3ImageBucket"/> makes the calls and translates the storage's answers; this class names
/// the bucket and the keys, and turns each answer into a cover outcome.
/// </summary>
internal sealed class S3CoverStorageAdapter : ICoverStorageGateway, IDisposable
{
    public const string BucketName = "catalogue";

    private readonly IAmazonS3 client;
    private readonly S3ImageBucket bucket;

    public S3CoverStorageAdapter(IAmazonS3 client, TimeProvider timeProvider, ILogger<S3CoverStorageAdapter> logger)
    {
        this.client = client;
        bucket = new S3ImageBucket(client, BucketName, timeProvider, logger);
    }

    /// <summary>The key of one image, such as <c>cover/42-standard.webp</c> (rule 3).</summary>
    public static string KeyOf(TitleId titleId, CoverSize size)
    {
        ArgumentNullException.ThrowIfNull(titleId);

        var name = size switch
        {
            CoverSize.Standard => "standard",
            CoverSize.Thumbnail => "thumbnail",
            _ => throw new ArgumentOutOfRangeException(nameof(size), size, "The size is not a cover size."),
        };
        return $"cover/{titleId}-{name}.webp";
    }

    /// <summary>Stores the image under its key, which replaces an earlier image, and creates a missing bucket (rule 3).</summary>
    public async Task<CoverWriteOutcome> StoreAsync(TitleId titleId, CoverImage image, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(image);

        return ToWriteOutcome(await bucket.PutAsync(KeyOf(titleId, image.Size), image.Content, cancellationToken));
    }

    /// <summary>Reads the image's bytes. A missing image and a missing bucket are both "not found" (rule 4).</summary>
    public async Task<ReadCoverGatewayResult> ReadAsync(TitleId titleId, CoverSize size, CancellationToken cancellationToken)
    {
        var (outcome, content) = await bucket.GetAsync(KeyOf(titleId, size), cancellationToken);
        return outcome switch
        {
            StorageCallOutcome.Succeeded => ReadCoverGatewayResult.Found(content),
            StorageCallOutcome.NotFound => ReadCoverGatewayResult.Failed(CoverReadOutcome.NotFound),
            StorageCallOutcome.AuthenticationFailed => ReadCoverGatewayResult.Failed(CoverReadOutcome.AuthenticationFailed),
            StorageCallOutcome.Unavailable => ReadCoverGatewayResult.Failed(CoverReadOutcome.Unavailable),
            _ => throw new InvalidOperationException($"The storage returned the unexpected outcome {outcome}."),
        };
    }

    /// <summary>Deletes the image. A missing image and a missing bucket count as deleted (rule 4).</summary>
    public async Task<CoverWriteOutcome> DeleteAsync(TitleId titleId, CoverSize size, CancellationToken cancellationToken) =>
        ToWriteOutcome(await bucket.DeleteAsync(KeyOf(titleId, size), cancellationToken));

    /// <summary>Creates the bucket; "bucket already exists" counts as success (rule 3).</summary>
    internal Task CreateBucketAsync(CancellationToken cancellationToken) => bucket.CreateBucketAsync(cancellationToken);

    public void Dispose() => client.Dispose();

    private static CoverWriteOutcome ToWriteOutcome(StorageCallOutcome outcome) => outcome switch
    {
        StorageCallOutcome.Succeeded => CoverWriteOutcome.Succeeded,
        StorageCallOutcome.AuthenticationFailed => CoverWriteOutcome.AuthenticationFailed,
        StorageCallOutcome.Unavailable => CoverWriteOutcome.Unavailable,
        _ => throw new InvalidOperationException($"The storage returned the unexpected outcome {outcome}."),
    };
}
