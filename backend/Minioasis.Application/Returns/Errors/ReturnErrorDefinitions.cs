using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Returns.Errors;

/// <summary>
/// The errors of the return capability (brief 008, part 3; brief 016, part 3; brief 055, part 3).
/// </summary>
public static class ReturnErrorDefinitions
{
    public static readonly ApplicationErrorDefinition InvalidPage =
        new("returns.invalid_page", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidBarcode =
        new("returns.invalid_barcode", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition BookNotFound =
        new("returns.book_not_found", ApplicationErrorCategory.NotFound);

    public static readonly ApplicationErrorDefinition NotOnLoan =
        new("returns.not_on_loan", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition Refused =
        new("returns.refused", ApplicationErrorCategory.Conflict);

    /// <summary>Koha refused the check-in because the copy is withdrawn (brief 055, rule 5).</summary>
    public static readonly ApplicationErrorDefinition Withdrawn =
        new("returns.withdrawn", ApplicationErrorCategory.Conflict);

    /// <summary>
    /// Koha found a reservation and did not set the book aside (rule 4). The book is returned, so this is no error
    /// response: the code travels in the reservation of the successful answer, with the trace identifier under which
    /// the cause is logged. It is internal, so it has no message.
    /// </summary>
    public static readonly ApplicationErrorDefinition ReservationNotSetAside =
        new("returns.reservation_not_set_aside", ApplicationErrorCategory.Unexpected);
}
