using Minioasis.Application.Covers.Models;
using Minioasis.Application.Covers.Outcomes;
using Minioasis.Application.Covers.Results;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Covers.Abstractions;

/// <summary>
/// Stores, reads, and deletes the images of a title's cover photo in Minioasis's own storage (brief 012, decision 2).
/// Each method makes one change or one read, within the storage's deadline. Cancellation by the caller is thrown as
/// <see cref="OperationCanceledException"/>.
/// </summary>
public interface ICoverStorageGateway
{
    /// <summary>Stores <paramref name="image"/> as the image of its size, and replaces an earlier one.</summary>
    Task<CoverWriteOutcome> StoreAsync(TitleId titleId, CoverImage image, CancellationToken cancellationToken);

    /// <summary>Returns the stored bytes of the image of <paramref name="size"/>, or the outcome that prevented it.</summary>
    Task<ReadCoverGatewayResult> ReadAsync(TitleId titleId, CoverSize size, CancellationToken cancellationToken);

    /// <summary>Deletes the image of <paramref name="size"/>. An image that does not exist counts as deleted.</summary>
    Task<CoverWriteOutcome> DeleteAsync(TitleId titleId, CoverSize size, CancellationToken cancellationToken);
}
