using System.Globalization;
using System.Text.RegularExpressions;

namespace Minioasis.Application.Fines.Models;

/// <summary>
/// The note of every correcting entry, "Corrects entry {No.}: {reason}" (brief 061, rule 2). Its beginning says which
/// entry was corrected. Only the types of a correcting entry may be read with it, because staff type the note of a
/// waiver and of a kept deposit themselves.
/// </summary>
internal static partial class CorrectionNote
{
    /// <summary>The note of the correction of the entry <paramref name="entryId"/>.</summary>
    public static string For(int entryId, string reason) => string.Create(CultureInfo.InvariantCulture, $"Corrects entry {entryId}: {reason}");

    /// <summary>The number of the entry that the note says was corrected, or <c>null</c> when it is no such note.</summary>
    public static int? EntryOf(string? note) =>
        note is not null
        && Beginning().Match(note) is { Success: true } match
        && int.TryParse(match.Groups[1].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out var entryId)
            ? entryId
            : null;

    [GeneratedRegex("^Corrects entry ([0-9]+): ", RegexOptions.CultureInvariant)]
    private static partial Regex Beginning();
}
