using Minioasis.Application.Loans.Models;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Loans.Abstractions;

/// <summary>
/// Reads a patron's current loans from the library system.
/// </summary>
public interface IListPatronLoansGateway
{
    /// <summary>
    /// Returns every current loan of the patron and no returned one, in any order, or <c>null</c> when the library
    /// system holds no such patron. A failure of Koha is thrown as <see cref="KohaFailedException"/>, and cancellation
    /// by the caller as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<IReadOnlyList<CurrentLoan>?> ListPatronLoansAsync(PatronId patronId, CancellationToken cancellationToken);
}
