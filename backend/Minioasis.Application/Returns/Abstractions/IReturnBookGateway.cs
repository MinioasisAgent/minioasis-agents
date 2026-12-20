using Minioasis.Application.Items.Models;
using Minioasis.Application.Loans.Models;
using Minioasis.Application.Returns.Models;
using Minioasis.Application.Returns.Results;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Titles.Models;

namespace Minioasis.Application.Returns.Abstractions;

/// <summary>
/// Returns a book in the library system, and marks its copy damaged before the return when staff ticked "Damaged"
/// (brief 044, part 3).
/// </summary>
public interface IReturnBookGateway
{
    /// <summary>
    /// Returns the book with this barcode in one request, which is sent exactly once and without any confirmation or
    /// override (brief 008, part 3, rules 2 to 4). Returns the return that the library system recorded, with the
    /// reservation that it found, or the outcome that prevented the return. A failure of Koha is thrown as
    /// <see cref="KohaFailedException"/>, and cancellation by the caller as <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<ReturnBookGatewayResult> ReturnBookAsync(Barcode barcode, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the copy whose barcode is exactly this one, or <c>null</c> when no copy has it (brief 044, rule 4). A
    /// failure of Koha is thrown as <see cref="KohaFailedException"/>.
    /// </summary>
    Task<CopyToReturn?> FindCopyAsync(Barcode barcode, CancellationToken cancellationToken);

    /// <summary>
    /// Marks the copy of the title damaged, and changes nothing else of it, in one write that is sent one time and never
    /// again (brief 044, rule 3; EX-010). Any answer other than success is thrown as <see cref="KohaFailedException"/>.
    /// </summary>
    Task MarkCopyDamagedAsync(TitleId titleId, ItemId itemId, CancellationToken cancellationToken);
}
