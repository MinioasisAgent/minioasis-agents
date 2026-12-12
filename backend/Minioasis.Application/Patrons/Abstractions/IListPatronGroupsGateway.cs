using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.Patrons.Abstractions;

/// <summary>
/// Reads the values that a patron's group may have.
/// </summary>
public interface IListPatronGroupsGateway
{
    /// <summary>
    /// Returns the values, or the outcome that prevented it. Cancellation by the caller is thrown as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<ListGatewayResult<GroupValue>> ListPatronGroupsAsync(CancellationToken cancellationToken);
}
