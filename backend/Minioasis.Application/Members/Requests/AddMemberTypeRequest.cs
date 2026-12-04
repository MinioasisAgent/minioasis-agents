namespace Minioasis.Application.Members.Requests;

/// <summary>
/// The input to add a member type: the eight values as the client sent them, not yet validated.
/// </summary>
/// <remarks>
/// Each value is null when the client's property was missing, was <c>null</c>, or had another JSON type than the
/// field needs: a string for the name, a number for the seven others. A number is the text of the JSON number exactly
/// as the client wrote it, such as <c>3.0</c> or <c>1e2</c>, so that its exact decimal value can be judged (brief 004,
/// part 3).
/// </remarks>
public sealed record AddMemberTypeRequest(
    string? Name,
    string? BookLimit,
    string? EnrolmentFee,
    string? MembershipMonths,
    string? LoanDays,
    string? Renewals,
    string? RenewalDays,
    string? FinePerDay);
