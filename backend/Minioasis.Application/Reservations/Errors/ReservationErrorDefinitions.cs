using Minioasis.Application.Shared.Errors;

namespace Minioasis.Application.Reservations.Errors;

/// <summary>
/// The errors of the reservation capability that a client can act on (brief 023, part 3).
/// </summary>
[ErrorDefinitions]
public static class ReservationErrorDefinitions
{
    public static readonly ApplicationErrorDefinition InvalidIdentifier =
        new("reservations.invalid_identifier", ApplicationErrorCategory.Validation);

    public static readonly ApplicationErrorDefinition InvalidRequest =
        new("reservations.invalid_request", ApplicationErrorCategory.Validation);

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

    public static readonly ApplicationErrorDefinition CopyOnShelf =
        new("reservations.copy_on_shelf", ApplicationErrorCategory.Conflict);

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
}
