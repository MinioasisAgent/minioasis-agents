namespace Minioasis.Application.Portraits.Responses;

/// <summary>
/// One stored image of a portrait: the WebP bytes exactly as they were stored.
/// </summary>
public sealed record PatronPortraitImageResponse(ReadOnlyMemory<byte> Content);
