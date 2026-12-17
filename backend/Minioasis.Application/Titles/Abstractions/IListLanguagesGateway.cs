using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Titles.Abstractions;

/// <summary>
/// Reads the languages from the library system.
/// </summary>
public interface IListLanguagesGateway
{
    /// <summary>
    /// Returns every language. A failure of Koha is thrown as <see cref="KohaFailedException"/>, and cancellation by
    /// the caller as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<IReadOnlyList<CatalogueValue>> ListLanguagesAsync(CancellationToken cancellationToken);
}
