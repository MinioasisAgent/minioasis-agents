using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Outcomes;
using Minioasis.Application.CatalogueLists.Results;

namespace Minioasis.Application.CatalogueLists.Abstractions;

/// <summary>
/// Reads an entry of a catalogue list and deletes it in the library system (brief 026, rule 4). Cancellation by the
/// caller is thrown as <see cref="OperationCanceledException"/>.
/// </summary>
public interface IDeleteCatalogueEntryGateway
{
    /// <summary>Returns the list that the entry belongs to, or the outcome that prevented it.</summary>
    Task<ReadCatalogueEntryGatewayResult> ReadCatalogueEntryAsync(
        CatalogueEntryId entryId,
        CancellationToken cancellationToken);

    /// <summary>Deletes the entry, one time and never again (rule 7), and returns the outcome.</summary>
    Task<DeleteCatalogueEntryOutcome> DeleteCatalogueEntryAsync(
        CatalogueEntryId entryId,
        CancellationToken cancellationToken);
}
