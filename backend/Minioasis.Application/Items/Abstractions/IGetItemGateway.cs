using Minioasis.Application.Items.Models;
using Minioasis.Application.Items.Responses;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Items.Abstractions;

/// <summary>
/// Reads one item from the library system.
/// </summary>
public interface IGetItemGateway
{
    /// <summary>
    /// Returns the item, or <c>null</c> when the library system holds no item with this number. A failure of Koha is
    /// thrown as <see cref="KohaFailedException"/>, and cancellation by the caller as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<GetItemResponse?> GetItemAsync(ItemId itemId, CancellationToken cancellationToken);
}
