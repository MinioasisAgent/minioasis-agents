using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Patrons.Abstractions;

/// <summary>
/// Creates the patron category of a new patron type in the library system.
/// </summary>
public interface IAddPatronCategoryGateway
{
    /// <summary>
    /// Creates the category with the code <paramref name="code"/>, and the name, the enrolment fee, and the membership
    /// length of <paramref name="patronType"/>, as an ordinary category for adults. The request is sent exactly one
    /// time (EX-010). The method returns when the library system confirmed the category with this code. A failure of
    /// Koha is thrown as <see cref="KohaFailedException"/>, and cancellation by the caller as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task AddPatronCategoryAsync(
        string code,
        NewPatronType patronType,
        CancellationToken cancellationToken);
}
