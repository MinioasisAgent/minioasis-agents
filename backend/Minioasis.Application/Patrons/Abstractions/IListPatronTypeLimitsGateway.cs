using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Patrons.Abstractions;

/// <summary>
/// Reads the limits of every patron type from the library system, in one request.
/// </summary>
public interface IListPatronTypeLimitsGateway
{
    /// <summary>
    /// Returns one entry for each patron type that has rules of its own, at most one for each code, or the outcome
    /// that prevented the read. Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<ListGatewayResult<PatronTypeRuleEntry>> ListPatronTypeLimitsAsync(CancellationToken cancellationToken);
}
