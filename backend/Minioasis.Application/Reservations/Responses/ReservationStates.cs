namespace Minioasis.Application.Reservations.Responses;

/// <summary>
/// The states of a patron's reservation as the client sees them (brief 023, part 3, rule 8).
/// </summary>
public static class ReservationStates
{
    public const string Queued = "queued";
    public const string ReadyForPickup = "readyForPickup";
    public const string SettingAside = "settingAside";
}
