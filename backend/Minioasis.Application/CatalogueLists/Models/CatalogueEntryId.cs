using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Minioasis.Application.CatalogueLists.Models;

/// <summary>
/// The number of an entry of a catalogue list in the library system: a whole number from 1 to 2147483647, under the
/// rule of an item's number (brief 026, part 3).
/// </summary>
public sealed record CatalogueEntryId
{
    private CatalogueEntryId(int value)
    {
        Value = value;
    }

    public int Value
    {
        get;
    }

    /// <summary>
    /// Accepts one or more ASCII digits without a leading zero, whose value fits in a 32-bit signed integer.
    /// White space, a sign, a decimal point, or any other character is refused.
    /// </summary>
    public static bool TryCreate(string? text, [NotNullWhen(true)] out CatalogueEntryId? entryId)
    {
        entryId = !string.IsNullOrEmpty(text)
            && text[0] != '0'
            && text.All(char.IsAsciiDigit)
            && int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
                ? new CatalogueEntryId(value)
                : null;
        return entryId is not null;
    }

    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
