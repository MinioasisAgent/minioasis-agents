namespace Minioasis.Application.Patrons.Models;

/// <summary>
/// Reads a number of a patron type by its decimal value, not by how it is written, so that <c>3</c>, <c>3.0</c>, and
/// <c>3e0</c> are the same whole number and <c>1.005</c> is not a whole multiple of 0.01 (brief 004, part 3).
/// </summary>
internal static class PatronTypeNumber
{
    /// <summary>Accepts a number whose value has no fraction and lies from <paramref name="minimum"/> to <paramref name="maximum"/>.</summary>
    public static bool TryReadWholeNumber(decimal? number, int minimum, int maximum, out int value)
    {
        var valid = number is { } given && given == decimal.Truncate(given) && given >= minimum && given <= maximum;
        value = valid ? (int)number!.Value : 0;
        return valid;
    }

    /// <summary>
    /// Accepts a number whose value is a whole multiple of 0.01 and lies from <paramref name="minimum"/> to
    /// <paramref name="maximum"/>.
    /// </summary>
    public static bool TryReadAmount(decimal? number, decimal minimum, decimal maximum, out decimal value)
    {
        var valid = number is { } given && decimal.Round(given, 2) == given && given >= minimum && given <= maximum;
        value = valid ? decimal.Truncate(number!.Value * 100m) / 100m : 0m;
        return valid;
    }
}
