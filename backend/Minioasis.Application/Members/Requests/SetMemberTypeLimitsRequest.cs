namespace Minioasis.Application.Members.Requests;

/// <summary>
/// The input to set the limits of a member type: its code from the address, and the five limits as the client sent
/// them, not yet validated.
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
    string? FinePerDay);
