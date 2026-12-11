using Minioasis.Application.Fines.Models;
using Minioasis.Application.Fines.Results;

namespace Minioasis.Application.Fines.Abstractions;

/// <summary>
/// Reads what the estimate of a late book's fine needs from the library system (brief 022, part 3, rule 7).
/// Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
/// </summary>
public interface IFineEstimateGateway
{
    /// <summary>Returns the effective fine rules of the patron category for all libraries and item types.</summary>
    Task<FinesGatewayResult<OverdueFineRules>> ReadFineRulesAsync(string categoryCode, CancellationToken cancellationToken);

    /// <summary>Returns whether the system preference <c>FinesIncludeGracePeriod</c> is on.</summary>
    Task<FinesGatewayResult<bool>> ReadFinesIncludeGracePeriodAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Returns the days from <paramref name="from"/> to <paramref name="to"/>, both included, on which the library
    /// of the setting <c>MINIOASIS_KOHA_LIBRARY_ID</c> is closed. The range is at most 365 days.
    /// </summary>
    Task<FinesGatewayResult<IReadOnlySet<DateOnly>>> ListClosedDaysAsync(
        DateOnly from,
        DateOnly to,
        CancellationToken cancellationToken);
}
