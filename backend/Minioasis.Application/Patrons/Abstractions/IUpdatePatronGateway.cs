using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;
using Minioasis.Application.Patrons.Results;

namespace Minioasis.Application.Patrons.Abstractions;

/// <summary>
/// Reads a patron before an edit, and changes the patron in the library system (brief 009, part 3). The change is
/// sent one time and is never repeated (EX-010).
/// </summary>
public interface IUpdatePatronGateway
{
    /// <summary>
    /// Returns the patron's category and library, or the outcome that prevented it. Cancellation by the caller is
    /// thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<StoredPatronGatewayResult> ReadPatronAsync(PatronId patronId, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces the patron's record with <paramref name="patron"/>, keeping the patron in
    /// <paramref name="libraryCode"/>, and returns the outcome. Cancellation by the caller is thrown as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<UpdatePatronOutcome> UpdatePatronAsync(
        PatronId patronId,
        NewPatron patron,
        string libraryCode,
        CancellationToken cancellationToken);
}
