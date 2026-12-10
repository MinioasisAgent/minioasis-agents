namespace Minioasis.Application.Portraits.Responses;

/// <summary>
/// The portrait of the patron <paramref name="Id"/> was stored or deleted. The route answers without a body
/// (brief 018, part 3).
/// </summary>
public sealed record PatronPortraitChangedResponse(string Id);
