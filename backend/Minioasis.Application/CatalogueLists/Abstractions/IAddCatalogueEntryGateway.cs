using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.CatalogueLists.Abstractions;

/// <summary>
/// Creates an entry of a catalogue list in the library system.
/// </summary>
public interface IAddCatalogueEntryGateway
{
    /// <summary>
    /// Sends the entry one time and never again (brief 026, rule 7), and returns the new entry's number, which is
    /// positive. A failure of Koha is thrown as <see cref="KohaFailedException"/>, and cancellation by the caller as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<int> AddCatalogueEntryAsync(
        CatalogueList list,
        string name,
        CancellationToken cancellationToken);
}
