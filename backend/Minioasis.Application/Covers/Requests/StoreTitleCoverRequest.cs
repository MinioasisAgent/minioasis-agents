namespace Minioasis.Application.Covers.Requests;

/// <summary>
/// The input to store a cover photo: the title number from the route and the two parts of the body, as the client
/// sent them, not yet validated (brief 012, part 3). Both parts are <c>null</c> when the body does not hold exactly
/// the parts <c>standard</c> and <c>thumbnail</c>.
/// </summary>
public sealed record StoreTitleCoverRequest(string? Id, byte[]? Standard, byte[]? Thumbnail);
