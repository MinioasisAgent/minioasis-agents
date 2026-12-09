using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;
using Minioasis.Application.Members.Results;

namespace Minioasis.Application.Members.Abstractions;

/// <summary>
/// Reads a patron before an edit, and changes the member in the library system (brief 009, part 3). The change is
/// sent one time and is never repeated (EX-010).
/// </summary>
public interface IUpdateMemberGateway
{
    /// <summary>
    /// Returns the patron's category and library, or the outcome that prevented it. Cancellation by the caller is
    /// thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<StoredMemberGatewayResult> ReadMemberAsync(MemberId memberId, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces the member's record with <paramref name="member"/>, keeping the patron in
    /// <paramref name="libraryCode"/>, and returns the outcome. Cancellation by the caller is thrown as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<UpdateMemberOutcome> UpdateMemberAsync(
        MemberId memberId,
        NewMember member,
        string libraryCode,
        CancellationToken cancellationToken);
}
