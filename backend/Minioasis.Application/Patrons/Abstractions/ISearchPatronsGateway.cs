using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Results;
using Minioasis.Application.Shared.Models;

namespace Minioasis.Application.Patrons.Abstractions;

/// <summary>
/// Searches the patrons that the library system holds, one page in one read.
/// </summary>
public interface ISearchPatronsGateway
{
    /// <summary>
    /// Returns the patrons that match <paramref name="search"/> in any of its ways, or every patron when the search
    /// matches every patron, and whose patron category is none of <paramref name="excludedCategoryCodes"/>. The
    /// library system orders them by <paramref name="order"/>, leaves out the categories, and counts the matches
    /// itself, so that the result holds the patrons of <paramref name="page"/> and the number of all matches.
    /// Otherwise returns the outcome that prevented it. Cancellation by the caller is thrown as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<SearchPatronsGatewayResult> SearchPatronsAsync(
        PatronSearch search,
        IReadOnlyCollection<string> excludedCategoryCodes,
        PatronOrder order,
        ListPage page,
        CancellationToken cancellationToken);
}
