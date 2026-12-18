using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.CatalogueLists.Abstractions;

/// <summary>
/// Reads the entries that have given numbers, whatever list they belong to, in one read (brief 032, part 3).
/// </summary>
public interface IReadCatalogueEntriesGateway
{
    /// <summary>
    /// Returns every entry whose number is in <paramref name="entryIds"/>, each with its list. A number that the
    /// library system does not hold has no entry in the answer. A failure of Koha is thrown as
    /// <see cref="KohaFailedException"/>, and cancellation by the caller as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<IReadOnlyList<CatalogueEntryOfList>> ReadCatalogueEntriesAsync(
        IReadOnlyCollection<CatalogueEntryId> entryIds,
        CancellationToken cancellationToken);
}
