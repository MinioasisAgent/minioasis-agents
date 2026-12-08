using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Results;

namespace Minioasis.Application.Members.Abstractions;

/// <summary>
/// Searches the members that the library system holds, in one read.
/// </summary>
public interface ISearchMembersGateway
{
    /// <summary>
    /// Returns the members that match <paramref name="search"/> in any of its ways and whose patron category is none of
    /// <paramref name="excludedCategoryCodes"/>, ordered by last name, then first name, then Koha number; at most
    /// <paramref name="limit"/> of them, with the number of all matches. Otherwise returns the outcome that prevented
    /// it. Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<SearchMembersGatewayResult> SearchMembersAsync(
        MemberSearch search,
        IReadOnlyCollection<string> excludedCategoryCodes,
        int limit,
        CancellationToken cancellationToken);
}
