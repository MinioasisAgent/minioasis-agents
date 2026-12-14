using Minioasis.Application.Loans.Models;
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
/// Returns a book by its barcode (brief 008, part 3).
/// </summary>
/// <remarks>
/// The barcode is checked without a call to Koha (rule 1). The gateway then sends the one write, which is never
/// repeated (rule 2; part 5; EX-010).
/// </remarks>
public sealed class ReturnBookUseCase(IReturnBookGateway gateway) : IUseCase<ReturnBookRequest, BookReturnResponse>
{
    private static readonly IReadOnlyDictionary<string, string> NoMetadata = new Dictionary<string, string>();

    public async Task<ApplicationResult<BookReturnResponse>> ExecuteAsync(ReturnBookRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.Barcode is null)
        {
            return Failure(ReturnErrorDefinitions.InvalidRequest, NoMetadata);
        }

        if (!Barcode.TryCreate(request.Barcode, out var barcode))
        {
            return Failure(ReturnErrorDefinitions.InvalidBarcode, NoMetadata);
        }

        var result = await gateway.ReturnBookAsync(barcode, cancellationToken);
        if (result.IsReturned)
        {
            return ApplicationResult<BookReturnResponse>.Success(ToResponse(result.Book));
        }

        var withBarcode = new Dictionary<string, string> { ["barcode"] = barcode.Value };
        return result.Outcome switch
        {
            ReturnBookOutcome.BookNotFound => Failure(ReturnErrorDefinitions.BookNotFound, withBarcode),
            ReturnBookOutcome.NotOnLoan => Failure(ReturnErrorDefinitions.NotOnLoan, withBarcode),
            ReturnBookOutcome.Refused => Failure(ReturnErrorDefinitions.Refused, withBarcode),
            ReturnBookOutcome.AuthenticationFailed => Failure(KohaErrorDefinitions.AuthenticationFailed, NoMetadata),
            ReturnBookOutcome.InvalidResponse => Failure(KohaErrorDefinitions.InvalidResponse, NoMetadata),
            ReturnBookOutcome.Unavailable => Failure(KohaErrorDefinitions.Unavailable, NoMetadata),
            _ => throw new InvalidOperationException($"The gateway returned the unknown outcome {result.Outcome}."),
        };
    }

    private static BookReturnResponse ToResponse(ReturnedBook book) =>
        new(
            book.BibliographicRecordId.ToString(CultureInfo.InvariantCulture),
            book.Barcode,
            book.Title,
            book.ReturnedAt,
            book.DueAt,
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
        ApplicationResult<BookReturnResponse>.Failure(new ApplicationError(definition, ReturnOperationNames.Return, metadata));
}
