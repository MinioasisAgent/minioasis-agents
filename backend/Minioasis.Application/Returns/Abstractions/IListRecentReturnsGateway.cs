using Minioasis.Application.Returns.Results;

namespace Minioasis.Application.Returns.Abstractions;

/// <summary>
/// Reads the most recent returns from the library system.
/// </summary>
public interface IListRecentReturnsGateway
{
    /// <summary>
    /// Returns the returned loans, newest return first, in the library system's order, or the outcome that prevented
    /// it (brief 008, part 3, rule 6). Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<ListRecentReturnsGatewayResult> ListRecentReturnsAsync(CancellationToken cancellationToken);
}
