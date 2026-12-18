using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Titles.Abstractions;

/// <summary>
/// Reads the material types from the library system.
/// </summary>
public interface IListMaterialTypesGateway
{
    /// <summary>
    /// Returns every material type. A failure of Koha is thrown as <see cref="KohaFailedException"/>, and cancellation
    /// by the caller as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<IReadOnlyList<CatalogueValue>> ListMaterialTypesAsync(CancellationToken cancellationToken);
}
