using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Portraits.Models;
using Minioasis.Application.Portraits.Outcomes;
using Minioasis.Application.Portraits.Results;

namespace Minioasis.Application.Portraits.Abstractions;

/// <summary>
/// Stores, reads, and deletes the images of a patron's portrait in Minioasis's own storage (brief 018, decision 8).
/// Each method makes one change or one read, within the storage's deadline. Cancellation by the caller is thrown as
/// <see cref="OperationCanceledException"/>.
/// </summary>
public interface IPortraitStorageGateway
{
    /// <summary>Stores <paramref name="image"/> as the image of its size, and replaces an earlier one.</summary>
    Task<PortraitWriteOutcome> StoreAsync(PatronId patronId, PortraitImage image, CancellationToken cancellationToken);

    /// <summary>Returns the stored bytes of the image of <paramref name="size"/>, or the outcome that prevented it.</summary>
    Task<ReadPortraitGatewayResult> ReadAsync(PatronId patronId, PortraitSize size, CancellationToken cancellationToken);

    /// <summary>Deletes the image of <paramref name="size"/>. An image that does not exist counts as deleted.</summary>
    Task<PortraitWriteOutcome> DeleteAsync(PatronId patronId, PortraitSize size, CancellationToken cancellationToken);
}
