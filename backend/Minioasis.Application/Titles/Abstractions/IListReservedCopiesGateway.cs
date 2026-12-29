using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Titles.Abstractions;

/// <summary>
/// Reads which copies the current reservations of the library system name, for the number of copies on the shelf in the
/// titles list (brief 010, part 3, rule 7).
/// </summary>
public interface IListReservedCopiesGateway
{
    /// <summary>
    /// Returns the item number of every copy that a current reservation names, of every title and patron. A reservation
    /// that names no copy adds nothing. A failure of Koha is thrown as <see cref="KohaFailedException"/>, and
    /// cancellation by the caller as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<IReadOnlySet<int>> ListReservedCopiesAsync(CancellationToken cancellationToken);
}
