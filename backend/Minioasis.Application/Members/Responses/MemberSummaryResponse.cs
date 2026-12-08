namespace Minioasis.Application.Members.Responses;

/// <summary>
/// One member in the result of a search (brief 006, part 3). Each text is <c>null</c> when Koha holds none, except the
/// member type name, which is the category's code when the category has no name.
/// </summary>
public sealed record MemberSummaryResponse(
    string Id,
    string? CardNumber,
    string? FirstName,
    string? LastName,
    string? ChineseName,
    string? Ic,
    string? Mobile,
    string MemberTypeName,
    string? ExpiryDate,
    bool Expired);
