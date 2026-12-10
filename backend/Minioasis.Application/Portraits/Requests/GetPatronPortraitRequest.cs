using Minioasis.Application.Portraits.Models;

namespace Minioasis.Application.Portraits.Requests;

/// <summary>
/// The input to get one image of a portrait: the patron number as the client sent it, and the size that the route
/// names.
/// </summary>
public sealed record GetPatronPortraitRequest(string? Id, PortraitSize Size);
