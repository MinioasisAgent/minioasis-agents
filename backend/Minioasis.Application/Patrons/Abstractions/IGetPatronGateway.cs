using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Responses;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Patrons.Abstractions;

/// <summary>
/// Reads one patron's record from the library system.
/// </summary>
public interface IGetPatronGateway
{
    /// <summary>
    /// Returns the record, or <c>null</c> when the library system holds no such patron. A failure of Koha is thrown as
    /// <see cref="KohaFailedException"/>, and cancellation by the caller as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<GetPatronResponse?> GetPatronAsync(PatronId patronId, CancellationToken cancellationToken);
}
