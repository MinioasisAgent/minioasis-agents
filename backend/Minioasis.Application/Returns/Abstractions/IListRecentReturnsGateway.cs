using Minioasis.Application.Returns.Results;
using Minioasis.Application.Shared.Models;

namespace Minioasis.Application.Returns.Abstractions;

/// <summary>
/// Reads the recent returns from the library system, one page at a time.
/// </summary>
public interface IListRecentReturnsGateway
{
    /// <summary>
    /// Returns the returned loans of <paramref name="page"/>, newest return first, in the library system's order, and
    /// the number of all returned loans, or the outcome that prevented it (brief 008, part 3, rule 6; brief 016,
    /// part 3, rule 6). Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<ListRecentReturnsGatewayResult> ListRecentReturnsAsync(ListPage page, CancellationToken cancellationToken);
}
