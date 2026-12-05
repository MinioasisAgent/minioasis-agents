using System.Buffers;

namespace Minioasis.Koha.Members.Adapters;

/// <summary>
/// Decides whether a log line may repeat Koha's <c>error_code</c> (brief 003, part 3, "Logging").
/// </summary>
internal static class KohaErrorCodeLogFilter
{
    /// <summary>The longest <c>error_code</c> of Koha that a log line repeats.</summary>
    private const int MaximumErrorCodeLength = 64;

    private static readonly SearchValues<char> ErrorCodeCharacters =
        SearchValues.Create("abcdefghijklmnopqrstuvwxyz0123456789_");

    /// <summary>
    /// Returns the code when it has only lower-case ASCII letters, digits, and underscores, as Koha's codes do, and
    /// <c>null</c> otherwise. Anything else could carry text from the request, such as the IC, or forge a log line.
    /// </summary>
    public static string? Filter(string? errorCode) =>
        errorCode is { Length: > 0 and <= MaximumErrorCodeLength } && !errorCode.AsSpan().ContainsAnyExcept(ErrorCodeCharacters)
            ? errorCode
            : null;
}
