namespace Minioasis.Application.Patrons.Responses;

/// <summary>
/// One patron in the result of a search (brief 006, part 3). Each text is <c>null</c> when Koha holds none, except the
/// patron type name, which is the category's code when the category has no name.
/// </summary>
public sealed record PatronSummaryResponse(
    string Id,
    string? CardNumber,
    string? FirstName,
    string? LastName,
    string? ChineseName,
    string? Ic,
    string? Mobile,
    string PatronTypeName,
    string? ExpiryDate,
    bool Expired);
