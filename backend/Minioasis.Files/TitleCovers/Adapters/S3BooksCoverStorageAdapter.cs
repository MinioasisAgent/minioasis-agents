using Amazon.S3;
using Microsoft.Extensions.Logging;
using Minioasis.Application.Titles.Models;
using Minioasis.Files.Shared.Storage;

namespace Minioasis.Files.TitleCovers.Adapters;

/// <summary>
/// Stores, reads, and deletes the images of a cover in the bucket <c>catalogue</c> of the storage, over S3, under keys
/// such as <c>cover/42-standard.webp</c> (brief 012, rules 3 and 4). <see cref="ImageStorage{TOwnerId}"/> does the work.
/// </summary>
internal sealed class S3BooksCoverStorageAdapter(IAmazonS3 client, TimeProvider timeProvider, ILogger<S3BooksCoverStorageAdapter> logger)
    : ImageStorage<TitleId>(client, BucketName, "cover", timeProvider, logger)
{
    public const string BucketName = "catalogue";
}
