using Minioasis.Application.History.Models;
using Minioasis.Application.History.Results;
using Minioasis.Application.Shared.Models;
using Minioasis.Application.Shared.Results;

namespace Minioasis.Application.History.Abstractions;

/// <summary>
/// Reads the library system's log of events, and the copies, titles, and patrons that a page of it names (brief 034,
/// part 3). Each method makes one read. A failure is returned as its outcome; cancellation by the caller is thrown as
/// <see cref="OperationCanceledException"/>.
/// </summary>
public interface IHistoryGateway
{
    /// <summary>
    /// Returns the events of <paramref name="page"/> among the log's rows that are events of
    /// <paramref name="query"/> (rules 2 and 3), in its order (brief 035, part 3), with the number of all of them. The
    /// library system filters, orders, and counts them itself, so that each page continues the previous one, and the
    /// two orders hold the same events and the same number (brief 035, rule 2).
    /// </summary>
    Task<HistoryLogGatewayResult> ReadLogAsync(HistoryQuery query, ListPage page, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the copies among <paramref name="numbers"/> that the library system still holds, in no set order.
    /// <paramref name="numbers"/> holds from 1 to <see cref="ListPage.MaximumSize"/> distinct positive numbers.
    /// </summary>
    Task<ListGatewayResult<HistoryCopy>> ReadCopiesAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken);

    /// <summary>As <see cref="ReadCopiesAsync"/>, for titles.</summary>
    Task<ListGatewayResult<HistoryTitle>> ReadTitlesAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken);

    /// <summary>As <see cref="ReadCopiesAsync"/>, for patrons.</summary>
    Task<ListGatewayResult<HistoryPerson>> ReadPatronsAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken);
}
