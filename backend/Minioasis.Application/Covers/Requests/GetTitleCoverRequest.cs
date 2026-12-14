using Minioasis.Application.Shared.Images;

namespace Minioasis.Application.Covers.Requests;

/// <summary>
/// The input to get one image of a cover photo: the title number as the client sent it, and the size that the route
/// names.
/// </summary>
public sealed record GetTitleCoverRequest(string? Id, ImageSize Size);
