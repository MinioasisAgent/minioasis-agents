using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Results;

namespace Minioasis.Application.Members.Abstractions;

/// <summary>
/// Reads the limits of every member type from the library system, in one request.
/// </summary>
public interface IListMemberTypeLimitsGateway
{
    /// <summary>
    /// Returns one entry for each member type that has rules of its own, at most one for each code, or the outcome
    /// that prevented the read. Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<ListGatewayResult<MemberTypeRuleEntry>> ListMemberTypeLimitsAsync(CancellationToken cancellationToken);
}
