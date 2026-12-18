using Minioasis.Application.CatalogueLists.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.CatalogueLists.Abstractions;

/// <summary>
/// Finds whether a title or a copy holds the number of an entry of a catalogue list, in one read (brief 033, part 3,
/// rule 3).
/// </summary>
public interface IFindCatalogueEntryUseGateway
{
    /// <summary>
    /// Looks in the place that holds entries of <paramref name="list"/>: a title's publisher, series, or tags, or a
    /// copy's source. Returns whether one record holds <paramref name="entryId"/>. A failure of Koha is thrown as
    /// <see cref="KohaFailedException"/>, and cancellation by the caller as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<bool> FindCatalogueEntryUseAsync(
        CatalogueList list,
        CatalogueEntryId entryId,
        CancellationToken cancellationToken);
}
