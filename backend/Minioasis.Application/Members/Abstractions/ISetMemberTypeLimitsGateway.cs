using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Outcomes;

namespace Minioasis.Application.Members.Abstractions;

/// <summary>
/// Sets the five limits of one member type in the library system.
/// </summary>
public interface ISetMemberTypeLimitsGateway
{
    /// <summary>
    /// Sets all five limits of the member type with the code <paramref name="memberTypeCode"/>, which the caller has
    /// found among Koha's categories or has just created. The request is sent exactly one time (EX-010). Cancellation
    /// by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<SetMemberTypeLimitsOutcome> SetMemberTypeLimitsAsync(
        string memberTypeCode,
        MemberTypeLimits limits,
        CancellationToken cancellationToken);
}
