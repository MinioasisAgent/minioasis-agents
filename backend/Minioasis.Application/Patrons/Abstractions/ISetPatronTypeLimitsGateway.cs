using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;

namespace Minioasis.Application.Patrons.Abstractions;

/// <summary>
/// Sets the five limits of one patron type in the library system.
/// </summary>
public interface ISetPatronTypeLimitsGateway
{
    /// <summary>
    /// Sets all five limits of the patron type with the code <paramref name="patronTypeCode"/>, which the caller has
    /// found among Koha's categories or has just created. The request is sent exactly one time (EX-010). Cancellation
    /// by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<PatronTypeWriteOutcome> SetPatronTypeLimitsAsync(
        string patronTypeCode,
        PatronTypeLimits limits,
        CancellationToken cancellationToken);
}
