using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Results;

namespace Minioasis.Application.Patrons.Abstractions;

/// <summary>
/// Reads one patron's record from the library system.
/// </summary>
public interface IGetPatronGateway
{
    /// <summary>
    /// Returns the record, or the outcome that prevented it. Cancellation by the caller is thrown as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<GetPatronGatewayResult> GetPatronAsync(PatronId patronId, CancellationToken cancellationToken);
}
