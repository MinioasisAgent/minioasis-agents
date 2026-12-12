namespace Minioasis.Application.Patrons.Requests;

/// <summary>
/// The input to add a patron type: the eleven values as the client sent them, not yet validated. A request whose
/// body could not be read as a JSON object is <see cref="Malformed"/>.
/// </summary>
/// <remarks>
/// Each value is null when the client's property was missing, was <c>null</c>, or had another JSON type than the
/// field needs: a string for the name, a number for the ten others. A number is the text of the JSON number exactly
/// as the client wrote it, such as <c>3.0</c> or <c>1e2</c>, so that its exact decimal value can be judged (brief 004,
/// part 3).
/// </remarks>
public sealed record AddPatronTypeRequest(
    string? Name,
    string? BookLimit,
    string? EnrolmentFee,
    string? MembershipMonths,
    string? LoanDays,
    string? Renewals,
    string? RenewalDays,
    string? FinePerDay,
    string? ReservationsAllowed,
    string? PickupDays,
    string? Deposit = null)
{
    /// <summary>The body is not a JSON object, or its content type is not JSON.</summary>
    public static AddPatronTypeRequest Malformed
    {
        get;
    } =
        new(null, null, null, null, null, null, null, null, null, null)
        {
            IsMalformed = true
        };

    public bool IsMalformed
    {
        get; init;
    }
}
