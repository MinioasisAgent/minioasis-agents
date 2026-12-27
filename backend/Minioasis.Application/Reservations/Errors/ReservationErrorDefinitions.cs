using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Reservations.Errors;

/// <summary>
/// The errors of the reservation capability that a client can act on (brief 023, part 3).
/// </summary>
public static class ReservationErrorDefinitions
{
    public static readonly ApplicationErrorDefinition InvalidIdentifier =
        new("reservations.invalid_identifier", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidPage =
        new("reservations.invalid_page", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition TitleNotFound =
        new("reservations.title_not_found", ApplicationErrorCategory.NotFound);

    public static readonly ApplicationErrorDefinition NotFound =
        new("reservations.not_found", ApplicationErrorCategory.NotFound);

    public static readonly ApplicationErrorDefinition PatronExpired =
        new("reservations.patron_expired", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition NoCopies =
        new("reservations.no_copies", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition AlreadyReserved =
        new("reservations.already_reserved", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition LimitReached =
        new("reservations.limit_reached", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition PatronOwes =
        new("reservations.patron_owes", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition PatronBlocked =
        new("reservations.patron_blocked", ApplicationErrorCategory.Conflict);

    /// <summary>
    /// Koha refused for a reason that no other code names. The placeholder <c>{reason}</c> holds Koha's code or status
    /// (rule 6; ER-011).
    /// </summary>
    public static readonly ApplicationErrorDefinition Refused =
        new("reservations.refused", ApplicationErrorCategory.Conflict);

    public static readonly ApplicationErrorDefinition ReadyForPickup =
        new("reservations.ready_for_pickup", ApplicationErrorCategory.Conflict);

    /// <summary>The barcode given to Set aside is empty or too long (rule 11).</summary>
    public static readonly ApplicationErrorDefinition InvalidBarcode =
        new("reservations.invalid_barcode", ApplicationErrorCategory.Validation);

    /// <summary>No copy has the barcode given to Set aside. The placeholder <c>{barcode}</c> holds it (rule 11).</summary>
    public static readonly ApplicationErrorDefinition CopyNotFound =
        new("reservations.copy_not_found", ApplicationErrorCategory.NotFound);

    /// <summary>
    /// The copy is not on the shelf, its title has no reservation in the queue, or the library system did not set it
    /// aside. The placeholder <c>{barcode}</c> holds the barcode (rule 11).
    /// </summary>
    public static readonly ApplicationErrorDefinition CannotSetAside =
        new("reservations.cannot_set_aside", ApplicationErrorCategory.Conflict);
}
