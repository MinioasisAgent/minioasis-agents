namespace Minioasis.Application.Reservations.Errors;

/// <summary>
/// The operation names that the log carries with every failure of the reservation capability.
/// </summary>
public static class ReservationOperationNames
{
    public const string List = "reservations.list";
    public const string Place = "reservations.place";
    public const string Cancel = "reservations.cancel";
    public const string ListReady = "reservations.list_ready";
}
