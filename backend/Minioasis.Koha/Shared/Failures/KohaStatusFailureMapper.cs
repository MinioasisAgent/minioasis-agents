using Minioasis.Application.Shared.Errors;

namespace Minioasis.Koha.Shared.Failures;

/// <summary>
/// Converts a status of Koha that is not a usable answer into one of the failures of
/// <see cref="KohaErrorDefinitions"/> (brief 003, part 3).
/// </summary>
internal static class KohaStatusFailureMapper
{
    /// <summary>
    /// 401 and 403 are an authentication failure, 429 and every 5xx mean that Koha is unavailable, and every other
    /// status is an invalid response.
    /// </summary>
    public static ApplicationErrorDefinition ToFailure(int status) => status switch
    {
        401 or 403 => KohaErrorDefinitions.AuthenticationFailed,
        429 or (>= 500 and <= 599) => KohaErrorDefinitions.Unavailable,
        _ => KohaErrorDefinitions.InvalidResponse,
    };
}
