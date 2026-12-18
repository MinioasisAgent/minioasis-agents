using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Titles.Abstractions;

/// <summary>
/// Creates a title in the library system.
/// </summary>
public interface IAddTitleGateway
{
    /// <summary>
    /// Sends the title one time and never again (brief 013, rule 9), and returns its number. A failure of Koha is
    /// thrown as <see cref="KohaFailedException"/>, and cancellation by the caller as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<TitleId> AddTitleAsync(NewTitle title, CancellationToken cancellationToken);
}
