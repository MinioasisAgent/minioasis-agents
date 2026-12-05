namespace Minioasis.Koha.Members.Adapters;

/// <summary>
/// The last three rows of the translation table of brief 003, part 3, which every Koha operation of add member
/// shares.
/// </summary>
internal enum KohaFailure
{
    AuthenticationFailed = 1,
    Unavailable,
    InvalidResponse,
}
