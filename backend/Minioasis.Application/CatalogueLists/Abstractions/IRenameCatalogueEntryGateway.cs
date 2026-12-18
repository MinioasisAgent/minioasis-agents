using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.CatalogueLists.Abstractions;

/// <summary>
/// Gives an entry of a catalogue list a new name in the library system, and changes nothing else (brief 033, decision
/// 1). A failure of Koha is thrown as <see cref="KohaFailedException"/>, and cancellation by the caller as
/// <see cref="OperationCanceledException"/>.
/// </summary>
public interface IRenameCatalogueEntryGateway
{
    /// <summary>
    /// Sends the new name one time and never again (brief 033, rule 4), and returns whether the library system renamed
    /// the entry; false means that it holds no such entry.
    /// </summary>
    Task<bool> RenameCatalogueEntryAsync(
        CatalogueEntryId entryId,
        string name,
        CancellationToken cancellationToken);
}
