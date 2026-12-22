using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Patrons.Abstractions;

/// <summary>
/// Sets the seven limits, the fine cap, and the price limit of one patron type in the library system.
/// </summary>
public interface ISetPatronTypeLimitsGateway
{
    /// <summary>
    /// Sets all seven limits, the fine cap <paramref name="fineCap"/>, and the price limit
    /// <paramref name="fineStopsAtPrice"/> of the patron type with the code <paramref name="patronTypeCode"/>, which the
    /// caller has found among Koha's categories or has just created, in one request. A <paramref name="fineCap"/> of
    /// null removes the type's own fine cap, and a <paramref name="fineStopsAtPrice"/> of true makes Koha stop each late
    /// fine of the type at the copy's price (brief 051, rule 2). The
    /// request is sent exactly one time (EX-010). A failure of Koha is thrown as <see cref="KohaFailedException"/>, and
    /// cancellation by the caller as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task SetPatronTypeLimitsAsync(
        string patronTypeCode,
        PatronTypeLimits limits,
        decimal? fineCap,
        bool fineStopsAtPrice,
        CancellationToken cancellationToken);
}
