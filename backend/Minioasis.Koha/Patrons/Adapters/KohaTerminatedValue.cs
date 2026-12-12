using Minioasis.Application.Patrons.Models;
using System.Globalization;

namespace Minioasis.Koha.Patrons.Adapters;

/// <summary>
/// The value of the patron attribute <c>TERMINATED</c>: the day of the termination as <c>YYYY-MM-DD</c>, a space, and
/// <c>withdrawn</c> or <c>rules</c> (brief 030, rule 6).
/// </summary>
internal static class KohaTerminatedValue
{
    private const string DateFormat = "yyyy-MM-dd";
    private const string Withdrawn = "withdrawn";
    private const string Rules = "rules";

    public static string Format(DateOnly on, TerminationReason reason) =>
        $"{on.ToString(DateFormat, CultureInfo.InvariantCulture)} {reason switch
        {
            TerminationReason.DepositWithdrawn => Withdrawn,
            TerminationReason.RulesBroken => Rules,
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "No such reason."),
        }}";

    /// <summary>Reads a value that <see cref="Format"/> wrote. Anything else, <c>null</c> included, cannot be read.</summary>
    public static bool TryParse(string? value, out DateOnly on, out TerminationReason reason)
    {
        on = default;
        reason = default;
        var parts = value?.Split(' ');
        if (parts is not { Length: 2 }
            || !DateOnly.TryParseExact(parts[0], DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out on))
        {
            return false;
        }

        switch (parts[1])
        {
            case Withdrawn:
                reason = TerminationReason.DepositWithdrawn;
                return true;
            case Rules:
                reason = TerminationReason.RulesBroken;
                return true;
            default:
                return false;
        }
    }
}
