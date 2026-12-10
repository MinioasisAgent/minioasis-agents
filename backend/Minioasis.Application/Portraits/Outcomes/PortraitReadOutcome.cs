namespace Minioasis.Application.Portraits.Outcomes;

/// <summary>
/// What can happen when the gateway reads one image of a portrait.
/// </summary>
public enum PortraitReadOutcome
{
    Found = 1,
    NotFound,
    AuthenticationFailed,
    Unavailable,
}
