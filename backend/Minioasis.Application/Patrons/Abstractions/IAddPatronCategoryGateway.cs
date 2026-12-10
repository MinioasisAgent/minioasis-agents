using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Outcomes;

namespace Minioasis.Application.Patrons.Abstractions;

/// <summary>
/// Creates the patron category of a new patron type in the library system.
/// </summary>
public interface IAddPatronCategoryGateway
{
    /// <summary>
    /// Creates the category with the code <paramref name="code"/>, and the name, the enrolment fee, and the membership
    /// length of <paramref name="patronType"/>, as an ordinary category for adults. The request is sent exactly one
    /// time (EX-010). <see cref="PatronTypeWriteOutcome.Written"/> means that the library system confirmed the
    /// category with this code. Cancellation by the caller is thrown as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<PatronTypeWriteOutcome> AddPatronCategoryAsync(
        string code,
        NewPatronType patronType,
        CancellationToken cancellationToken);
}
