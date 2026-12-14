using Amazon.S3;
using Microsoft.Extensions.Logging;
using Minioasis.Application.Patrons.Models;
using Minioasis.Files.Shared.Storage;

namespace Minioasis.Files.Portraits.Adapters;

/// <summary>
/// Stores, reads, and deletes the images of a patron's portrait in the bucket <c>patrons</c> of the storage, over S3,
/// under keys such as <c>portrait/42-standard.webp</c>, named by the Koha patron number (brief 018, rules 3 and 4;
/// decision 5). <see cref="ImageStorage{TOwnerId}"/> does the work.
/// </summary>
internal sealed class S3PortraitStorageAdapter(IAmazonS3 client, TimeProvider timeProvider, ILogger<S3PortraitStorageAdapter> logger)
    : ImageStorage<PatronId>(client, BucketName, "portrait", timeProvider, logger)
{
    /// <summary>The bucket of patron files, beside <c>catalogue</c> (brief 018, decision 4).</summary>
    public const string BucketName = "patrons";
}
