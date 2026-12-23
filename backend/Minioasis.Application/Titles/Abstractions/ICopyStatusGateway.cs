using Minioasis.Application.Items.Models;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Titles.Abstractions;

/// <summary>
/// Reads a copy's status, marks the copy as lost or as found (brief 031, part 3), and withdraws it or puts it back
/// (brief 055, part 3) in the library system. A failure of Koha is thrown as <see cref="KohaFailedException"/>, and
/// cancellation by the caller as <see cref="OperationCanceledException"/>.
/// </summary>
public interface ICopyStatusGateway
{
    /// <summary>
    /// Returns the copy's status codes, or <c>null</c> when the copy is not found. A title that does not exist, and a
    /// copy that does not belong to the title, are not found.
    /// </summary>
    Task<IReadOnlyList<string>?> ReadCopyStatusAsync(TitleId titleId, ItemId copyId, CancellationToken cancellationToken);

    /// <summary>
    /// Sends only the copy's lost status, one time and never again (brief 031, rule 4): lost when <paramref name="lost"/> is true,
    /// otherwise not lost. Returns <c>false</c> when the title has no copy with this number.
    /// </summary>
    Task<bool> SetCopyLostAsync(TitleId titleId, ItemId copyId, bool lost, CancellationToken cancellationToken);

    /// <summary>
    /// Sends only the copy's withdrawn status, one time and never again (brief 055, rule 3): withdrawn when
    /// <paramref name="withdrawn"/> is true, otherwise back in use. Returns <c>false</c> when the title has no copy with
    /// this number.
    /// </summary>
    Task<bool> SetCopyWithdrawnAsync(TitleId titleId, ItemId copyId, bool withdrawn, CancellationToken cancellationToken);
}
