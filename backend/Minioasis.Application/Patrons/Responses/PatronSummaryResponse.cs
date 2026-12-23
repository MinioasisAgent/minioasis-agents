using Minioasis.Application.Patrons.Models;

namespace Minioasis.Application.Patrons.Responses;

/// <summary>
/// One patron in the result of a search (brief 006, part 3; brief 016, part 3). Each text is <c>null</c> when Koha holds none, except the
/// patron type name, which is the category's code when the category has no name. <c>State</c> is the patron's status
/// (brief 030, rule 2).
/// </summary>
public sealed record PatronSummaryResponse(
    string Id,
    string? CardNumber,
    string? FirstName,
    string? LastName,
    string? ChineseName,
    string? IdNumber,
    string? Mobile,
    string PatronTypeName,
    PatronGender? Gender,
    string? DateEnrolled,
    string? ExpiryDate,
    bool Expired,
    string? Note,
    PatronState State = PatronState.Active);
