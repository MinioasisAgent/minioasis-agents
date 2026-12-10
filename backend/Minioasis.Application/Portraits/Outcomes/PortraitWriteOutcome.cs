namespace Minioasis.Application.Portraits.Outcomes;

/// <summary>
/// What can happen when the gateway stores or deletes one image of a portrait.
/// </summary>
public enum PortraitWriteOutcome
{
    Succeeded = 1,
    AuthenticationFailed,
    Unavailable,
}
