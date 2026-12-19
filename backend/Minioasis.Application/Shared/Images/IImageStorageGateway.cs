using Minioasis.Application.Shared.Files;

namespace Minioasis.Application.Shared.Images;

/// <summary>
/// Stores, reads, and deletes the two images of a photo in Minioasis's own storage: the cover photo of a title, whose
/// owner is a <c>TitleId</c> (brief 012, decision 2), or the portrait of a patron, whose owner is a <c>PatronId</c>
/// (brief 018, decision 8). Each method makes one change or one read, within the storage's deadline. Cancellation by
/// the caller is thrown as <see cref="OperationCanceledException"/>.
/// </summary>
/// <typeparam name="TOwnerId">The identifier of the record that the photo belongs to.</typeparam>
public interface IImageStorageGateway<TOwnerId>
    where TOwnerId : notnull
{
    /// <summary>Stores <paramref name="content"/> as the image of <paramref name="size"/>, and replaces an earlier one.</summary>
    Task<FileWriteOutcome> StoreAsync(TOwnerId ownerId, ImageSize size, ReadOnlyMemory<byte> content, CancellationToken cancellationToken);

    /// <summary>Returns the stored bytes of the image of <paramref name="size"/>, or the outcome that prevented it.</summary>
    Task<ReadFileGatewayResult> ReadAsync(TOwnerId ownerId, ImageSize size, CancellationToken cancellationToken);

    /// <summary>Deletes the image of <paramref name="size"/>. An image that does not exist counts as deleted.</summary>
    Task<FileWriteOutcome> DeleteAsync(TOwnerId ownerId, ImageSize size, CancellationToken cancellationToken);
}
