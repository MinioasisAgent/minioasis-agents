using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Results;

namespace Minioasis.Application.CatalogueLists.Abstractions;

/// <summary>
/// Creates an entry of a catalogue list in the library system.
/// </summary>
public interface IAddCatalogueEntryGateway
{
    /// <summary>
    /// Sends the entry one time and never again (brief 026, rule 7), and returns the new entry's number or the outcome
    /// that prevented it. Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<AddCatalogueEntryGatewayResult> AddCatalogueEntryAsync(
        CatalogueList list,
        string name,
        CancellationToken cancellationToken);
}
