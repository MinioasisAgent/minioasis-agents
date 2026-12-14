using Amazon.S3;
using Microsoft.Extensions.Logging;
using Minioasis.Application.Shared.Files;
using Minioasis.Application.Shared.Images;

namespace Minioasis.Files.Shared.Storage;

/// <summary>
/// The two WebP images of a photo in one bucket of the storage, one photo for each owner (brief 012, rule 3; brief
/// 018, rule 3). It names each image's key after its owner and its size, and stores it with the content type
/// <c>image/webp</c>; <see cref="FileStorage"/> makes the calls and translates the storage's answers.
/// </summary>
/// <typeparam name="TOwnerId">The identifier of the record that a photo belongs to.</typeparam>
internal abstract class ImageStorage<TOwnerId>(
    IAmazonS3 client,
    string bucketName,
    string keyPrefix,
    TimeProvider timeProvider,
    ILogger logger)
    : FileStorage(client, bucketName, timeProvider, logger), IImageStorageGateway<TOwnerId>
    where TOwnerId : notnull
{
    private const string WebPContentType = "image/webp";

    /// <summary>The key of one image, such as <c>cover/42-standard.webp</c>: the prefix, the owner, and the size.</summary>
    public string KeyOf(TOwnerId ownerId, ImageSize size)
    {
        ArgumentNullException.ThrowIfNull(ownerId);

        var name = size switch
        {
            ImageSize.Standard => "standard",
            ImageSize.Thumbnail => "thumbnail",
            _ => throw new ArgumentOutOfRangeException(nameof(size), size, "The size is not an image size."),
        };
        return $"{keyPrefix}/{ownerId}-{name}.webp";
    }

    /// <summary>Stores the image under its key, which replaces an earlier image, and creates a missing bucket.</summary>
    public Task<FileWriteOutcome> StoreAsync(
        TOwnerId ownerId,
        ImageSize size,
        ReadOnlyMemory<byte> content,
        CancellationToken cancellationToken) =>
        PutAsync(KeyOf(ownerId, size), content, WebPContentType, cancellationToken);

    /// <summary>Reads the image's bytes. A missing image and a missing bucket are both "not found".</summary>
    public Task<ReadFileGatewayResult> ReadAsync(TOwnerId ownerId, ImageSize size, CancellationToken cancellationToken) =>
        GetAsync(KeyOf(ownerId, size), cancellationToken);

    /// <summary>Deletes the image. A missing image and a missing bucket count as deleted.</summary>
    public Task<FileWriteOutcome> DeleteAsync(TOwnerId ownerId, ImageSize size, CancellationToken cancellationToken) =>
        DeleteAsync(KeyOf(ownerId, size), cancellationToken);
}
