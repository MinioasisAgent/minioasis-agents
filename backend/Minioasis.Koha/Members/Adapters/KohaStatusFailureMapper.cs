namespace Minioasis.Koha.Members.Adapters;

/// <summary>
/// Converts a status of Koha that is not a usable answer into a <see cref="KohaFailure"/> (brief 003, part 3).
/// </summary>
internal static class KohaStatusFailureMapper
{
    /// <summary>
    /// 401 and 403 are an authentication failure, 429 and every 5xx mean that Koha is unavailable, and every other
    /// status is an invalid response.
    /// </summary>
    public static KohaFailure ToFailure(int status) => status switch
    {
        401 or 403 => KohaFailure.AuthenticationFailed,
        429 or (>= 500 and <= 599) => KohaFailure.Unavailable,
        _ => KohaFailure.InvalidResponse,
    };
}
