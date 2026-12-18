using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.CatalogueLists.Abstractions;

/// <summary>
/// Reads one entry of a catalogue list by its number, before it is renamed or removed (brief 026, part 3, rule 4;
/// brief 033, part 3).
/// </summary>
public interface IReadCatalogueEntryGateway
{
    /// <summary>
    /// Returns the entry's name and the list that it belongs to, or <c>null</c> when the library system holds no such
    /// entry. A failure of Koha is thrown as <see cref="KohaFailedException"/>, and cancellation by the caller as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<CatalogueEntryOfList?> ReadCatalogueEntryAsync(
        CatalogueEntryId entryId,
        CancellationToken cancellationToken);
}
