namespace Minioasis.Application.Titles.Models;

/// <summary>
/// How the title capability reads a text field (brief 013, rule 2): white space around it is removed as brief 003,
/// part 3, defines it, which is what <see cref="string.Trim()"/> removes, and a character is one UTF-16 code unit.
/// </summary>
internal static class TextFields
{
    /// <summary>A text of 1 to <paramref name="maximum"/> characters after trimming.</summary>
    public static bool TryRequired(string? text, int maximum, out string value)
    {
        value = text?.Trim() ?? string.Empty;
        return value.Length >= 1 && value.Length <= maximum;
    }

    /// <summary>
    /// The trimmed text, or null when the field is missing, null, or empty after trimming. Such a field is absent and
    /// is not sent to the library system.
    /// </summary>
    public static string? Optional(string? text)
    {
        var trimmed = text?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    /// <summary>
    /// Whether <paramref name="value"/>, which is trimmed, is the value that the record holds now, which an edit accepts
    /// even when it is not in its list or is not a valid number (brief 014, rule 2; brief 032, rule 3; brief 050,
    /// rule 2). The held value is trimmed too, and the two must be equal exactly.
    /// </summary>
    public static bool IsHeld(string value, string? held) =>
        string.Equals(value, held?.Trim(), StringComparison.Ordinal);
}
