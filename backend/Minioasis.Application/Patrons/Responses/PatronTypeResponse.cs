namespace Minioasis.Application.Patrons.Responses;

/// <summary>
/// One patron type: its code, its name, its enrolment fee, and the six values that brief 004 adds. Each of the six is
/// null when Koha holds no usable value for it.
/// </summary>
public sealed record PatronTypeResponse(
    string Id,
    string Name,
    decimal EnrolmentFee,
    int? MembershipMonths,
    int? BookLimit,
    int? LoanDays,
    int? Renewals,
    int? RenewalDays,
    decimal? FinePerDay);
