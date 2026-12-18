using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Loans.Abstractions;

/// <summary>
/// Reads how many renewals the library system allows for a patron type.
/// </summary>
public interface IGetRenewalsAllowedGateway
{
    /// <summary>
    /// Returns the number of renewals that the library system's effective rule allows for the patron type with this
    /// code, <c>null</c> when it holds no usable number (brief 021, rule 10). A failure of Koha is thrown as
    /// <see cref="KohaFailedException"/>, and cancellation by the caller as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<int?> GetRenewalsAllowedAsync(string patronTypeCode, CancellationToken cancellationToken);
}
