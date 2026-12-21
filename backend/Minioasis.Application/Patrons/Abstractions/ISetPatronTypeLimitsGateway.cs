using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Patrons.Abstractions;

/// <summary>
/// Sets the seven limits and the fine cap of one patron type in the library system.
/// </summary>
public interface ISetPatronTypeLimitsGateway
{
    /// <summary>
    /// Sets all seven limits and the fine cap <paramref name="fineCap"/> of the patron type with the code
    /// <paramref name="patronTypeCode"/>, which the caller has found among Koha's categories or has just created, in
    /// one request. A <paramref name="fineCap"/> of null removes the type's own fine cap (brief 051, rule 2). The
    /// request is sent exactly one time (EX-010). A failure of Koha is thrown as <see cref="KohaFailedException"/>, and
    /// cancellation by the caller as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task SetPatronTypeLimitsAsync(
        string patronTypeCode,
        PatronTypeLimits limits,
        decimal? fineCap,
        CancellationToken cancellationToken);
}
