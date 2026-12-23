using Minioasis.Application.Loans.Models;
using Minioasis.Application.Patrons.UseCases;
using Minioasis.Application.Returns.Abstractions;
using Minioasis.Application.Returns.Errors;
using Minioasis.Application.Returns.Models;
using Minioasis.Application.Returns.Outcomes;
using Minioasis.Application.Returns.Requests;
using Minioasis.Application.Returns.Responses;
using Minioasis.Application.Shared.Errors;
using Minioasis.Application.Shared.Results;
using Minioasis.Application.Shared.UseCases;
using System.Globalization;

namespace Minioasis.Application.Returns.UseCases;

/// <summary>
/// Returns a book by its barcode (brief 008, part 3), and marks its copy damaged first when staff ticked "Damaged"
/// (brief 044, part 3).
/// </summary>
/// <remarks>
/// The barcode is checked without a call to Koha (brief 008, rule 1). The gateway then sends the return, which is never
/// repeated (brief 008, rule 2; part 5; EX-010). With "Damaged" ticked, the copy is read first: a barcode that no copy
/// has, or a copy that is not on loan, ends the request without any write (brief 044, rule 4). A copy that Koha does
/// not yet hold as damaged is marked damaged before the return, never after (rules 3 and 5).
/// </remarks>
public sealed class ReturnBookUseCase(IReturnBookGateway gateway, LibraryCalendar calendar) : IUseCase<ReturnBookRequest, BookReturnResponse>
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<BookReturnResponse>> ExecuteAsync(ReturnBookRequest request, CancellationToken cancellationToken)
    {
        if (request.Barcode is null)
        {
            return Failure(RequestErrorDefinitions.InvalidRequest, NoMetadata);
        }

        if (!Barcode.TryCreate(request.Barcode, out var barcode))
        {
            return Failure(ReturnErrorDefinitions.InvalidBarcode, NoMetadata);
        }

        var withBarcode = new Dictionary<string, string> { ["barcode"] = barcode.Value };
        if (request.Damaged)
        {
            var copy = await gateway.FindCopyAsync(barcode, cancellationToken);
            if (copy is null)
            {
                return Failure(ReturnErrorDefinitions.BookNotFound, withBarcode);
            }

            if (!copy.OnLoan)
            {
                return Failure(ReturnErrorDefinitions.NotOnLoan, withBarcode);
            }

            if (!copy.Damaged)
            {
                await gateway.MarkCopyDamagedAsync(copy.TitleId, copy.ItemId, cancellationToken);
            }
        }

        var result = await gateway.ReturnBookAsync(barcode, cancellationToken);
        if (result.IsReturned)
        {
            return ApplicationResult<BookReturnResponse>.Success(ToResponse(result.Book));
        }

        return result.Outcome switch
        {
            ReturnBookOutcome.BookNotFound => Failure(ReturnErrorDefinitions.BookNotFound, withBarcode),
            ReturnBookOutcome.NotOnLoan => Failure(ReturnErrorDefinitions.NotOnLoan, withBarcode),
            ReturnBookOutcome.Refused => Failure(ReturnErrorDefinitions.Refused, withBarcode),
            ReturnBookOutcome.Withdrawn => Failure(ReturnErrorDefinitions.Withdrawn, withBarcode),
            _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {result.Outcome}."),
        };
    }

    private BookReturnResponse ToResponse(ReturnedBook book) =>
        new(
            book.BibliographicRecordId.ToString(CultureInfo.InvariantCulture),
            book.Barcode,
            book.Title,
            book.ReturnedAt,
            book.DueAt,
            ReturnRules.DaysLate(book.ReturnedAt, book.DueAt, calendar),
            book.Damaged,
            ReturnRules.ToResponse(book.Patron),
            ToResponse(book.Reservation));

    /// <summary>
    /// A reservation that Koha set aside names the reader. One that Koha did not set aside names no reader, and carries
    /// the code <c>returns.reservation_not_set_aside</c> and Koha's cause for the log (rule 4).
    /// </summary>
    private static ReservationResponse? ToResponse(FoundReservation? reservation) =>
        reservation switch
        {
            null => null,
            { SetAside: true } => new ReservationResponse(true, null, ReturnRules.ToResponse(reservation.Reader), null),
            _ => new ReservationResponse(false, ReturnErrorDefinitions.ReservationNotSetAside.Code, null, reservation.Cause),
        };

    private static ApplicationResult<BookReturnResponse> Failure(
        ApplicationErrorDefinition definition,
        IReadOnlyDictionary<string, string> metadata) =>
        ApplicationResult<BookReturnResponse>.Failure(new ApplicationError(definition, metadata));
}
