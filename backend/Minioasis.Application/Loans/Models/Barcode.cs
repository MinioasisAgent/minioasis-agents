using System.Diagnostics.CodeAnalysis;

namespace Minioasis.Application.Loans.Models;

/// <summary>
/// An item's barcode as staff scanned or typed it, without the white space around it (brief 007, part 3, rule 1).
/// </summary>
public sealed record Barcode
{
    /// <summary>The most characters that a barcode may have after the white space around it is removed.</summary>
    public const int MaximumLength = 32;

    private Barcode(string value)
    {
        Value = value;
    }

    public string Value
    {
        get;
    }

    /// <summary>
    /// Removes the white space around the text, as <see cref="string.Trim()"/> does (brief 003, part 3), and accepts
    /// the result when it has 1 to <see cref="MaximumLength"/> characters, counted as UTF-16 code units.
    /// </summary>
    public static bool TryCreate(string text, [NotNullWhen(true)] out Barcode? barcode)
    {
        ArgumentNullException.ThrowIfNull(text);

        var trimmed = text.Trim();
        barcode = trimmed.Length is >= 1 and <= MaximumLength ? new Barcode(trimmed) : null;
        return barcode is not null;
    }

    public override string ToString() => Value;
}
