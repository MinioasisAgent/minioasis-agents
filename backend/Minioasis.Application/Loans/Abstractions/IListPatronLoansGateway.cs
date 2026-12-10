using Minioasis.Application.Loans.Results;
using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Loans.Abstractions;

/// <summary>
/// Reads a patron's current loans from the library system.
/// </summary>
public interface IListPatronLoansGateway
{
    /// <summary>
    /// Returns every current loan of the patron and no returned one, in any order, or the outcome that prevented it.
    /// Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<ListPatronLoansGatewayResult> ListPatronLoansAsync(PatronId patronId, CancellationToken cancellationToken);
}
