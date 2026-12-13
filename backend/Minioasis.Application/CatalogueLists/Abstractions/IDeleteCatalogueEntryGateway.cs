using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Outcomes;

namespace Minioasis.Application.CatalogueLists.Abstractions;

/// <summary>
/// Deletes an entry of a catalogue list in the library system (brief 026, part 3, rule 4). Cancellation by the caller
/// is thrown as <see cref="OperationCanceledException"/>.
/// </summary>
public interface IDeleteCatalogueEntryGateway
{
    /// <summary>Deletes the entry, one time and never again (brief 033, rule 4), and returns the outcome.</summary>
    Task<DeleteCatalogueEntryOutcome> DeleteCatalogueEntryAsync(
        CatalogueEntryId entryId,
        CancellationToken cancellationToken);
}
