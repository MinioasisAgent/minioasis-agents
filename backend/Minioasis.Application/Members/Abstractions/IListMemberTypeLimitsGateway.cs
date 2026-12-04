using Minioasis.Application.Members.Results;

namespace Minioasis.Application.Members.Abstractions;

/// <summary>
/// Reads the limits of every member type from the library system, in one request.
/// </summary>
public interface IListMemberTypeLimitsGateway
{
    /// <summary>
    /// Returns the limits of each member type that has rules of its own, or the outcome that prevented the read.
    /// Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<ListMemberTypeLimitsGatewayResult> ListMemberTypeLimitsAsync(CancellationToken cancellationToken);
}
