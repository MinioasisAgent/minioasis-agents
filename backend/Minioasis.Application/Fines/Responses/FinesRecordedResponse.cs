namespace Minioasis.Application.Fines.Responses;

/// <summary>
/// The library system recorded a payment, a waiver, or a deposit movement for the patron <paramref name="PatronId"/>.
/// The route answers without a body (briefs 022 and 060, part 3).
/// </summary>
public sealed record FinesRecordedResponse(string PatronId);
