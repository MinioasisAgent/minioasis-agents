using Minioasis.Application.Loans.Models;
using Minioasis.Application.Returns.Results;

namespace Minioasis.Application.Returns.Abstractions;

/// <summary>
/// Returns a book in the library system.
/// </summary>
public interface IReturnBookGateway
{
    /// <summary>
    /// Returns the book with this barcode in one request, which is sent exactly once and without any confirmation or
    /// override (brief 008, part 3, rules 2 to 4). Returns the return that the library system recorded, with the
    /// reservation that it found, or the outcome that prevented the return. Cancellation by the caller is thrown as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<ReturnBookGatewayResult> ReturnBookAsync(Barcode barcode, CancellationToken cancellationToken);
}
