using Minioasis.Application.Loans.Results;

namespace Minioasis.Application.Loans.Abstractions;

/// <summary>
/// Reads how many renewals the library system allows for a patron type.
/// </summary>
public interface IGetRenewalsAllowedGateway
{
    /// <summary>
    /// Returns the number of renewals that the library system's effective rule allows for the patron type with this
    /// code, <c>null</c> when it holds no usable number, or the outcome that prevented the read (brief 021, rule 10).
    /// Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<GetRenewalsAllowedGatewayResult> GetRenewalsAllowedAsync(string patronTypeCode, CancellationToken cancellationToken);
}
