namespace Minioasis.Application.History.Responses;

/// <summary>
/// The patron that an event names: the number as a decimal string, the card number as the library system holds it, and
/// the name, "{first name} {last name}", or the one of them that it holds, or <c>null</c> (brief 049, part 3, rule 4).
/// </summary>
public sealed record HistoryPatronResponse(string Id, string? CardNumber, string? Name);
