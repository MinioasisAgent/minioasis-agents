namespace Minioasis.Application.Titles.Outcomes;

/// <summary>
/// What can happen when the gateway is asked to read a copy before it is saved (brief 026, part 3, <c>updateCopy</c>).
/// </summary>
public enum ReadCopyOutcome
{
    Found = 1,
    CopyNotFound,
    AuthenticationFailed,
    InvalidResponse,
    Unavailable,
}
