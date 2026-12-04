namespace Minioasis.Application.Members.Requests;

/// <summary>
/// The input to set the limits of a member type: its code from the address, and the five limits as the client sent
/// them, not yet validated. A request whose body could not be read as a JSON object is the result of
/// <see cref="Malformed"/>.
/// </summary>
/// <remarks>
/// Each limit is null when the client's property was missing, was <c>null</c>, or was not a JSON number. Otherwise
/// it is the text of the JSON number exactly as the client wrote it (brief 004, part 3).
/// </remarks>
public sealed record SetMemberTypeLimitsRequest(
    string? Id,
    string? BookLimit,
    string? LoanDays,
    string? Renewals,
    string? RenewalDays,
    string? FinePerDay)
{
    /// <summary>The body is not a JSON object, or its content type is not JSON.</summary>
    public static SetMemberTypeLimitsRequest Malformed(string? id) =>
        new(id, null, null, null, null, null)
        {
            IsMalformed = true
        };

    public bool IsMalformed
    {
        get; init;
    }
}
