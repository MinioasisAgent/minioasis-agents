namespace Minioasis.Application.Portraits.Requests;

/// <summary>
/// The input to delete a portrait: the patron number as the client sent it, not yet validated.
/// </summary>
public sealed record DeletePatronPortraitRequest(string? Id);
