namespace Minioasis.Application.History.Responses;

/// <summary>
/// The patron that an event names: the number as a decimal string, the card number as the library system holds it, and
/// the name, "{last name}, {first name}", or the one of them that it holds, or <c>null</c> (brief 034, step 2).
/// </summary>
public sealed record HistoryPatronResponse(string Id, string? CardNumber, string? Name);
