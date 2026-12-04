using System.Buffers;

namespace Minioasis.Koha.Members.Adapters;

/// <summary>
/// The last three rows of the translation table of brief 003, part 3, which every Koha operation of add member
/// shares, and the internal code that the log names for each (brief 001).
/// </summary>
internal enum KohaFailure
{
    AuthenticationFailed = 1,
    Unavailable,
    InvalidResponse,
}

internal static class KohaFailures
{
    /// <summary>The longest <c>error_code</c> of Koha that a log line repeats.</summary>
    private const int MaximumErrorCodeLength = 64;

    private static readonly SearchValues<char> ErrorCodeCharacters =
        SearchValues.Create("abcdefghijklmnopqrstuvwxyz0123456789_");

    /// <summary>
    /// Translates a status that is not a usable answer: 401 and 403 are an authentication failure, 429 and every
    /// 5xx mean that Koha is unavailable, and every other status is an invalid response.
    /// </summary>
    public static KohaFailure OfStatus(int status) => status switch
    {
        401 or 403 => KohaFailure.AuthenticationFailed,
        429 or (>= 500 and <= 599) => KohaFailure.Unavailable,
        _ => KohaFailure.InvalidResponse,
    };

    public static string InternalCode(KohaFailure failure) => failure switch
    {
        KohaFailure.AuthenticationFailed => "koha.authentication_failed",
        KohaFailure.Unavailable => "koha.unavailable",
        _ => "koha.invalid_response",
    };

    /// <summary>
    /// Koha's <c>error_code</c> as a log line may hold it: only a code of lower-case ASCII letters, digits, and
    /// underscores, as Koha's codes are. Anything else could carry text from the request, such as the IC, or forge
    /// a log line, so it is left out.
    /// </summary>
    public static string? LoggableErrorCode(string? errorCode) =>
        errorCode is { Length: > 0 and <= MaximumErrorCodeLength } && !errorCode.AsSpan().ContainsAnyExcept(ErrorCodeCharacters)
            ? errorCode
            : null;
}
