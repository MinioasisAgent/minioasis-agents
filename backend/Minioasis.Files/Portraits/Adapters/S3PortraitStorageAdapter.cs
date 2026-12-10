using Amazon.S3;
using Microsoft.Extensions.Logging;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Portraits.Abstractions;
using Minioasis.Application.Portraits.Models;
using Minioasis.Application.Portraits.Outcomes;
using Minioasis.Application.Portraits.Results;
using Minioasis.Files.Shared.Storage;

namespace Minioasis.Files.Portraits.Adapters;

/// <summary>
/// Stores, reads, and deletes the images of a patron's portrait in the bucket <c>patrons</c> of the storage, over S3
/// (brief 018, rules 3 and 4). <see cref="S3ImageBucket"/> makes the calls and translates the storage's answers; this
/// class names the bucket and the keys, and turns each answer into a portrait outcome.
/// </summary>
internal sealed class S3PortraitStorageAdapter : IPortraitStorageGateway, IDisposable
{
    /// <summary>The bucket of patron files, beside <c>catalogue</c> (brief 018, decision 4).</summary>
    public const string BucketName = "patrons";

    private readonly IAmazonS3 client;
    private readonly S3ImageBucket bucket;

    public S3PortraitStorageAdapter(IAmazonS3 client, TimeProvider timeProvider, ILogger<S3PortraitStorageAdapter> logger)
    {
        this.client = client;
        bucket = new S3ImageBucket(client, BucketName, timeProvider, logger);
    }

    /// <summary>
    /// The key of one image, such as <c>portrait/42-standard.webp</c>, named by the Koha patron number (rule 3;
    /// decision 5).
    /// </summary>
    public static string KeyOf(PatronId patronId, PortraitSize size)
    {
        ArgumentNullException.ThrowIfNull(patronId);

        var name = size switch
        {
            PortraitSize.Standard => "standard",
            PortraitSize.Thumbnail => "thumbnail",
            _ => throw new ArgumentOutOfRangeException(nameof(size), size, "The size is not a portrait size."),
        };
        return $"portrait/{patronId}-{name}.webp";
    }

    /// <summary>Stores the image under its key, which replaces an earlier image, and creates a missing bucket (rule 3).</summary>
    public async Task<PortraitWriteOutcome> StoreAsync(PatronId patronId, PortraitImage image, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(image);

        return ToWriteOutcome(await bucket.PutAsync(KeyOf(patronId, image.Size), image.Content, cancellationToken));
    }

    /// <summary>Reads the image's bytes. A missing image and a missing bucket are both "not found" (rule 4).</summary>
    public async Task<ReadPortraitGatewayResult> ReadAsync(PatronId patronId, PortraitSize size, CancellationToken cancellationToken)
    {
        var (outcome, content) = await bucket.GetAsync(KeyOf(patronId, size), cancellationToken);
        return outcome switch
        {
            StorageCallOutcome.Succeeded => ReadPortraitGatewayResult.Found(content),
            StorageCallOutcome.NotFound => ReadPortraitGatewayResult.Failed(PortraitReadOutcome.NotFound),
            StorageCallOutcome.AuthenticationFailed => ReadPortraitGatewayResult.Failed(PortraitReadOutcome.AuthenticationFailed),
            StorageCallOutcome.Unavailable => ReadPortraitGatewayResult.Failed(PortraitReadOutcome.Unavailable),
            _ => throw new InvalidOperationException($"The storage returned the unexpected outcome {outcome}."),
        };
    }

    /// <summary>Deletes the image. A missing image and a missing bucket count as deleted (rule 4).</summary>
    public async Task<PortraitWriteOutcome> DeleteAsync(PatronId patronId, PortraitSize size, CancellationToken cancellationToken) =>
        ToWriteOutcome(await bucket.DeleteAsync(KeyOf(patronId, size), cancellationToken));

    /// <summary>Creates the bucket; "bucket already exists" counts as success (rule 3).</summary>
    internal Task CreateBucketAsync(CancellationToken cancellationToken) => bucket.CreateBucketAsync(cancellationToken);

    public void Dispose() => client.Dispose();

    private static PortraitWriteOutcome ToWriteOutcome(StorageCallOutcome outcome) => outcome switch
    {
        StorageCallOutcome.Succeeded => PortraitWriteOutcome.Succeeded,
        StorageCallOutcome.AuthenticationFailed => PortraitWriteOutcome.AuthenticationFailed,
        StorageCallOutcome.Unavailable => PortraitWriteOutcome.Unavailable,
        _ => throw new InvalidOperationException($"The storage returned the unexpected outcome {outcome}."),
    };
}
