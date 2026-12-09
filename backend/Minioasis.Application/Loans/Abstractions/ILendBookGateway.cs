using Minioasis.Application.Loans.Models;
using Minioasis.Application.Loans.Results;
using Minioasis.Application.Members.Models;

namespace Minioasis.Application.Loans.Abstractions;

/// <summary>
/// Lends a book in the library system.
/// </summary>
public interface ILendBookGateway
{
    /// <summary>
    /// Finds the item with exactly this barcode, asks the library system whether the member may borrow it, and only
    /// then lends it, without any confirmation or override (brief 007, part 3, rules 3 to 6). Returns the new loan, or
    /// the outcome that prevented it. The member must exist. Cancellation by the caller is thrown as
    /// <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<LendBookGatewayResult> LendBookAsync(MemberId memberId, Barcode barcode, CancellationToken cancellationToken);
}
