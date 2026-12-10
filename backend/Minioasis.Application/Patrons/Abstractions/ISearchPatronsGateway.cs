using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Results;

namespace Minioasis.Application.Patrons.Abstractions;

/// <summary>
/// Searches the patrons that the library system holds, in one read.
/// </summary>
public interface ISearchPatronsGateway
{
    /// <summary>
    /// Returns the patrons that match <paramref name="search"/> in any of its ways and whose patron category is none of
    /// <paramref name="excludedCategoryCodes"/>, ordered by last name, then first name, then Koha number; at most
    /// <paramref name="limit"/> of them, with the number of all matches. Otherwise returns the outcome that prevented
    /// it. Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<SearchPatronsGatewayResult> SearchPatronsAsync(
        PatronSearch search,
        IReadOnlyCollection<string> excludedCategoryCodes,
        int limit,
        CancellationToken cancellationToken);
}
