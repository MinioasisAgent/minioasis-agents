using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Models;
using Minioasis.Application.Titles.Results;

namespace Minioasis.Application.Titles.Abstractions;

/// <summary>
/// Creates a copy of a title in the library system.
/// </summary>
public interface IAddCopyGateway
{
    /// <summary>
    /// Sends the copy one time and never again (brief 013, rule 9), and returns the new copy. A failure of Koha is
    /// thrown as <see cref="KohaFailedException"/>, and cancellation by the caller as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<AddCopyGatewayResult> AddCopyAsync(TitleId titleId, NewCopy copy, CancellationToken cancellationToken);
}
