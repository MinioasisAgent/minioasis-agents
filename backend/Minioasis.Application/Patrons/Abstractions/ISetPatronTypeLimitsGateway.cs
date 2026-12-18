using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Patrons.Abstractions;

/// <summary>
/// Sets the five limits of one patron type in the library system.
/// </summary>
public interface ISetPatronTypeLimitsGateway
{
    /// <summary>
    /// Sets all five limits of the patron type with the code <paramref name="patronTypeCode"/>, which the caller has
    /// found among Koha's categories or has just created. The request is sent exactly one time (EX-010). A failure of
    /// Koha is thrown as <see cref="KohaFailedException"/>, and cancellation by the caller as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task SetPatronTypeLimitsAsync(
        string patronTypeCode,
        PatronTypeLimits limits,
        CancellationToken cancellationToken);
}
