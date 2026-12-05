namespace Minioasis.Application.Members.Models;

/// <summary>
/// The five limits of one member type as Koha holds them. Each is null when Koha holds no usable value for it
/// (brief 004, part 3, "How the rules are read for the list").
/// </summary>
public sealed record StoredMemberTypeLimits(
    int? BookLimit,
    int? LoanDays,
    int? Renewals,
    int? RenewalDays,
    decimal? FinePerDay)
{
    /// <summary>The limits of a member type for which Koha holds no rules of its own.</summary>
    public static StoredMemberTypeLimits NotSet { get; } = new(null, null, null, null, null);
}
