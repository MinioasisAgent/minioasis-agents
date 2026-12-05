using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Results;

namespace Minioasis.Application.Members.Abstractions;

/// <summary>
/// Reads one member's record from the library system.
/// </summary>
public interface IGetMemberGateway
{
    /// <summary>
    /// Returns the record, or the outcome that prevented it. Cancellation by the caller is thrown as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<GetMemberGatewayResult> GetMemberAsync(MemberId memberId, CancellationToken cancellationToken);
}
