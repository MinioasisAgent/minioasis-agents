namespace Minioasis.Koha.Shared.Failures;

/// <summary>
/// The last three rows of the translation table of brief 003, part 3, which the Koha operations of the member and
/// loan capabilities share.
/// </summary>
internal enum KohaFailure
{
    AuthenticationFailed = 1,
    Unavailable,
    InvalidResponse,
}
