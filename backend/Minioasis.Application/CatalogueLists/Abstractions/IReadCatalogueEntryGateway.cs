using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.CatalogueLists.Results;

namespace Minioasis.Application.CatalogueLists.Abstractions;

/// <summary>
/// Reads one entry of a catalogue list by its number, before it is renamed or removed (brief 026, part 3, rule 4;
/// brief 033, part 3).
/// </summary>
public interface IReadCatalogueEntryGateway
{
    /// <summary>
    /// Returns the entry's name and the list that it belongs to, or the outcome that prevented it. Cancellation by the
    /// caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<ReadCatalogueEntryGatewayResult> ReadCatalogueEntryAsync(
        CatalogueEntryId entryId,
        CancellationToken cancellationToken);
}
