using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Results;

namespace Minioasis.Application.Members.Abstractions;

/// <summary>
/// Reads the values that a member's group may have.
/// </summary>
public interface IListMemberGroupsGateway
{
    /// <summary>
    /// Returns the values, or the outcome that prevented it. Cancellation by the caller is thrown as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<ListGatewayResult<GroupValue>> ListMemberGroupsAsync(CancellationToken cancellationToken);
}
