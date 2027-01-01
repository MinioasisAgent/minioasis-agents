namespace Minioasis.Application.Fines.Responses;

/// <summary>
/// The library system recorded a payment, a waiver, a deposit movement, or a correction for the patron <paramref name="PatronId"/>.
/// The route answers without a body (briefs 022, 060, and 061, part 3).
/// </summary>
public sealed record FinesRecordedResponse(string PatronId);
