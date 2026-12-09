namespace Minioasis.Application.Covers.Outcomes;

/// <summary>
/// What can happen when the gateway stores or deletes one image of a cover.
/// </summary>
public enum CoverWriteOutcome
{
    Succeeded = 1,
    AuthenticationFailed,
    Unavailable,
}
