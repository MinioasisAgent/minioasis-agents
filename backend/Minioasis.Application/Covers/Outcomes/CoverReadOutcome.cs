namespace Minioasis.Application.Covers.Outcomes;

/// <summary>
/// What can happen when the gateway reads one image of a cover.
/// </summary>
public enum CoverReadOutcome
{
    Found = 1,
    NotFound,
    AuthenticationFailed,
    Unavailable,
}
