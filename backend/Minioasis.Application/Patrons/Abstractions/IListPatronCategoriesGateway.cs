using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Patrons.Abstractions;

/// <summary>
/// Reads every patron category that the library system holds, those of the category type "Staff" included.
/// </summary>
public interface IListPatronCategoriesGateway
{
    /// <summary>
    /// Returns the categories. A failure of Koha is thrown as <see cref="KohaFailedException"/>, and cancellation by
    /// the caller as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<IReadOnlyList<PatronCategory>> ListPatronCategoriesAsync(CancellationToken cancellationToken);
}
