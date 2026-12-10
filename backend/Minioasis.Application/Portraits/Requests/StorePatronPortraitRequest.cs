namespace Minioasis.Application.Portraits.Requests;

/// <summary>
/// The input to store a portrait: the patron number from the route and the two parts of the body, as the client sent
/// them, not yet validated (brief 018, part 3). Both parts are <c>null</c> when the body does not hold exactly the
/// parts <c>standard</c> and <c>thumbnail</c>.
/// </summary>
public sealed record StorePatronPortraitRequest(string? Id, byte[]? Standard, byte[]? Thumbnail);
