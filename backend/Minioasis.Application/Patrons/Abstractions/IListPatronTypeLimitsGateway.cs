using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Patrons.Abstractions;

/// <summary>
/// Reads the limits and the fine cap of every patron type from the library system, in one request.
/// </summary>
public interface IListPatronTypeLimitsGateway
{
    /// <summary>
    /// Returns one entry for each patron type that has rules of its own, at most one for each code. A failure of Koha
    /// is thrown as <see cref="KohaFailedException"/>, and cancellation by the caller as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<IReadOnlyList<PatronTypeRuleEntry>> ListPatronTypeLimitsAsync(CancellationToken cancellationToken);
}
