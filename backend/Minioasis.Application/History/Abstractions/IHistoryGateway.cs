using Minioasis.Application.History.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;

namespace Minioasis.Application.History.Abstractions;

/// <summary>
/// Reads the library system's log of events, and the copies, titles, and patrons that a page of it names (brief 034,
/// part 3). The Telegram links use its two reads of patrons too (brief 062, part 3). Each method makes one read. A
/// failure of Koha is thrown as <see cref="KohaFailedException"/>, and cancellation by the caller as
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
    Task<ListedPage<LoggedEvent>> ReadLogAsync(HistoryQuery query, ListPage page, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the copies among <paramref name="numbers"/> that the library system still holds, in no set order.
    /// <paramref name="numbers"/> holds from 1 to <see cref="ListPage.MaximumSize"/> distinct positive numbers.
    /// </summary>
    Task<IReadOnlyList<HistoryCopy>> ReadCopiesAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken);

    /// <summary>As <see cref="ReadCopiesAsync"/>, for titles.</summary>
    Task<IReadOnlyList<HistoryTitle>> ReadTitlesAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken);

    /// <summary>As <see cref="ReadCopiesAsync"/>, for patrons.</summary>
    Task<IReadOnlyList<HistoryPerson>> ReadPatronsAsync(IReadOnlyCollection<int> numbers, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the number of the patron whose card number equals <paramref name="cardNumber"/>, or <c>null</c> when no
    /// patron has it (brief 049, part 3, rule 2). <paramref name="cardNumber"/> is ASCII digits without leading zeros.
    /// </summary>
    Task<int?> FindPatronAsync(string cardNumber, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the numbers of at most <paramref name="limit"/> copies whose title contains every one of
    /// <paramref name="titleWords"/> and whose barcode equals <paramref name="barcode"/>, both without regard to letter
    /// case, in no set order (brief 053, part 3, rule 2). Each word is a part of the title that holds no white space, and
    /// matches only itself. An empty list of words, or a <c>null</c> barcode, does not limit the copies, but not both.
    /// </summary>
    Task<IReadOnlyList<int>> FindCopiesAsync(
        IReadOnlyList<string> titleWords,
        string? barcode,
        int limit,
        CancellationToken cancellationToken);
}
