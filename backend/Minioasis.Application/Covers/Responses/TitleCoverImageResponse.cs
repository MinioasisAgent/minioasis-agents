namespace Minioasis.Application.Covers.Responses;

/// <summary>
/// One stored image of a cover photo: the WebP bytes exactly as they were stored.
/// </summary>
public sealed record TitleCoverImageResponse(ReadOnlyMemory<byte> Content);
