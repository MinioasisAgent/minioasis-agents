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
    /// Returns what the edit needs of the patron's stored record, or the outcome that prevented it. Cancellation by the
    /// caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<StoredPatronGatewayResult> ReadPatronAsync(PatronId patronId, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces the patron's record with <paramref name="details"/>, and sends the library, the category, both dates,
    /// the group, and every attribute other than the IC back as <paramref name="stored"/> holds them (brief 028, rule
    /// 4). Returns the outcome. Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<UpdatePatronOutcome> UpdatePatronAsync(
        PatronId patronId,
        PatronDetails details,
        StoredPatron stored,
        CancellationToken cancellationToken);
}
