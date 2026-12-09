using Minioasis.Application.Shared.Results;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Titles.Abstractions;

/// <summary>
/// Reads the languages from the library system.
/// </summary>
public interface IListLanguagesGateway
{
    /// <summary>
    /// Returns every language, or the outcome that prevented it. Cancellation by the caller is thrown as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<ListGatewayResult<CatalogueValue>> ListLanguagesAsync(CancellationToken cancellationToken);
}
