using System.Text.Json.Nodes;

namespace Minioasis.Koha.Shared.Http;

/// <summary>
/// The conditions that the searches put in Koha's query parameter <c>q</c>.
/// </summary>
internal static class KohaQuery
{
    /// <summary>
    /// A <c>-like</c> condition that the value contains <paramref name="text"/>. The backslash, <c>%</c>, and <c>_</c> of
    /// the text are escaped with a backslash, so that each matches only itself (test Koha, 26.11, 2026-12-08). Koha
    /// compares without regard to letter case (test Koha, 26.11, 2026-12-10).
    /// </summary>
    public static JsonObject Contains(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var escaped = text
            .Replace(@"\", @"\\", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal)
            .Replace("_", @"\_", StringComparison.Ordinal);
        return new JsonObject { ["-like"] = $"%{escaped}%" };
    }
}
