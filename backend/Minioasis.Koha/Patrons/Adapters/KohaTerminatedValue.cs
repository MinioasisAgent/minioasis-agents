using Minioasis.Application.Patrons.Models;
using System.Globalization;

namespace Minioasis.Koha.Patrons.Adapters;

/// <summary>
/// The value of the patron attribute <c>TERMINATED</c> (brief 030, rule 6): the day of the termination as
/// <c>YYYY-MM-DD</c>, a space, and <c>withdrawn</c>, <c>donated</c> followed by a space and the amount with two decimal
/// places, or <c>rules</c> followed by a space and the explanation. A value <c>rules</c> without an explanation was
/// written before explanations existed.
/// </summary>
internal static class KohaTerminatedValue
{
    private const string DateFormat = "yyyy-MM-dd";
    private const string AmountFormat = "0.00";
    private const string Withdrawn = "withdrawn";
    private const string Donated = "donated";
    private const string Rules = "rules";

    public static string Format(DateOnly on, TerminationReason reason, decimal? donated, string? explanation)
    {
        var day = on.ToString(DateFormat, CultureInfo.InvariantCulture);
        return reason switch
        {
            TerminationReason.DepositWithdrawn => $"{day} {Withdrawn}",
            TerminationReason.DepositDonated when donated is { } amount =>
                $"{day} {Donated} {amount.ToString(AmountFormat, CultureInfo.InvariantCulture)}",
            TerminationReason.RulesBroken when explanation is not null => $"{day} {Rules} {explanation}",
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "No such reason, or its detail is missing."),
        };
    }

    /// <summary>
    /// Reads a value that <see cref="Format"/> wrote, or an old value <c>{date} rules</c>. Anything else,
    /// <c>null</c> included, gives a termination without a date or a reason.
    /// </summary>
    public static PatronTermination Parse(string? value)
    {
        var unreadable = new PatronTermination(null, null);
        var parts = value?.Split(' ', 2);
        if (parts is not { Length: 2 }
            || !DateOnly.TryParseExact(parts[0], DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var on))
        {
            return unreadable;
        }

        var rest = parts[1];
        if (rest == Withdrawn)
        {
            return new PatronTermination(on, TerminationReason.DepositWithdrawn);
        }

        if (rest == Rules)
        {
            return new PatronTermination(on, TerminationReason.RulesBroken);
        }

        if (rest.StartsWith($"{Rules} ", StringComparison.Ordinal))
        {
            return new PatronTermination(on, TerminationReason.RulesBroken, Explanation: rest[(Rules.Length + 1)..]);
        }

        return rest.StartsWith($"{Donated} ", StringComparison.Ordinal)
            && decimal.TryParse(rest[(Donated.Length + 1)..], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)
                ? new PatronTermination(on, TerminationReason.DepositDonated, Donated: amount)
                : unreadable;
    }
}
