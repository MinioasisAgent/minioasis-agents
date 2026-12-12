namespace Minioasis.Application.Fines.Responses;

/// <summary>
/// The library system recorded a payment or a waiver for the patron <paramref name="PatronId"/>. The route answers
/// without a body (brief 022, part 3).
/// </summary>
public sealed record FinesRecordedResponse(string PatronId);
