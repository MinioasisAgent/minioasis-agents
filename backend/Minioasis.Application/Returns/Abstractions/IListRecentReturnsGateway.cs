using Minioasis.Application.Returns.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Models;

namespace Minioasis.Application.Returns.Abstractions;

/// <summary>
/// Reads the recent returns from the library system, one page at a time.
/// </summary>
public interface IListRecentReturnsGateway
{
    /// <summary>
    /// Returns the returned loans of <paramref name="page"/>, newest return first, in the library system's order, and
    /// the number of all returned loans (brief 008, part 3, rule 6; brief 016, part 3, rule 6). A failure of Koha is
    /// thrown as <see cref="KohaFailedException"/>, and cancellation by the caller as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<ListedPage<ReturnedLoan>> ListRecentReturnsAsync(ListPage page, CancellationToken cancellationToken);
}
