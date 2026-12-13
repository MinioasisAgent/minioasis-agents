using Minioasis.Application.Memberships.Requests;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Minioasis.Application.Memberships.Models;

/// <summary>
/// The valid body of an upgrade or a renewal: the patron type that staff chose, and the amount and the expiration date
/// that the dialog showed (brief 029, part 3, and rule 4).
/// </summary>
public sealed record MembershipChange(string PatronTypeId, decimal Amount, DateOnly ExpiryDate)
{
    /// <summary>The longest patron type code that the contract accepts.</summary>
    private const int MaxPatronTypeLength = 10;

    /// <summary>
    /// Accepts a patron type of 1 to 10 characters, an amount of 0 or more with at most two decimal places, and an
    /// expiration date written as <c>YYYY-MM-DD</c>. Anything else is <c>membership.invalid_request</c>.
    /// </summary>
    public static bool TryCreate(ChangeMembershipRequest request, [NotNullWhen(true)] out MembershipChange? change)
    {
        ArgumentNullException.ThrowIfNull(request);

        change = request.PatronTypeId is { Length: > 0 and <= MaxPatronTypeLength } patronTypeId
            && request.Amount is >= 0m and var amount
            && decimal.Round(amount, 2) == amount
            && DateOnly.TryParseExact(request.ExpiryDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var expiryDate)
                ? new MembershipChange(patronTypeId, amount, expiryDate)
                : null;
        return change is not null;
    }
}
