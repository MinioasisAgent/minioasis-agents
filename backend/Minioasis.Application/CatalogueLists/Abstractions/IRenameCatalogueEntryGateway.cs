using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Outcomes;

namespace Minioasis.Application.CatalogueLists.Abstractions;

/// <summary>
/// Gives an entry of a catalogue list a new name in the library system, and changes nothing else (brief 033,
/// decision 1). Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
/// </summary>
public interface IRenameCatalogueEntryGateway
{
    /// <summary>Sends the new name one time and never again (brief 033, rule 4), and returns the outcome.</summary>
    Task<RenameCatalogueEntryOutcome> RenameCatalogueEntryAsync(
        CatalogueEntryId entryId,
        string name,
        CancellationToken cancellationToken);
}
