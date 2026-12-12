using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.CatalogueLists.Abstractions;

/// <summary>
/// Reads the entries of a catalogue list that have a given name, in one read.
/// </summary>
public interface IFindCatalogueEntryGateway
{
    /// <summary>
    /// Returns the entries of <paramref name="list"/> whose name the library system finds equal to
    /// <paramref name="name"/>. The library system's comparison may be looser than the rules of brief 026, so the
    /// caller compares the names itself. Otherwise returns the outcome that prevented it. Cancellation by the caller
    /// is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<ListGatewayResult<CatalogueEntry>> FindCatalogueEntriesAsync(
        CatalogueList list,
        string name,
        CancellationToken cancellationToken);
}
