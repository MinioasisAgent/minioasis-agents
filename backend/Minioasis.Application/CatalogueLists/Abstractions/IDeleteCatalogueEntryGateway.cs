using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.CatalogueLists.Abstractions;

/// <summary>
/// Deletes an entry of a catalogue list in the library system (brief 026, part 3, rule 4). A failure of Koha is thrown
/// as <see cref="KohaFailedException"/>, and cancellation by the caller as <see cref="OperationCanceledException"/>.
/// </summary>
public interface IDeleteCatalogueEntryGateway
{
    /// <summary>
    /// Deletes the entry, one time and never again (brief 033, rule 4), and returns whether it deleted it; false means
    /// that the library system holds no such entry.
    /// </summary>
    Task<bool> DeleteCatalogueEntryAsync(
        CatalogueEntryId entryId,
        CancellationToken cancellationToken);
}
