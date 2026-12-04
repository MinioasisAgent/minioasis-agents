using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;

namespace Minioasis.Application.Members.Abstractions;

/// <summary>
/// Creates the patron category of a new member type in the library system.
/// </summary>
public interface IAddPatronCategoryGateway
{
    /// <summary>
    /// Creates the category with the code <paramref name="code"/>, and the name, the enrolment fee, and the membership
    /// length of <paramref name="memberType"/>, as an ordinary category for adults. The request is sent exactly one
    /// time (EX-010). <see cref="MemberTypeWriteOutcome.Written"/> means that the library system confirmed the
    /// category with this code. Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<MemberTypeWriteOutcome> AddPatronCategoryAsync(
        string code,
        NewMemberType memberType,
        CancellationToken cancellationToken);
}
