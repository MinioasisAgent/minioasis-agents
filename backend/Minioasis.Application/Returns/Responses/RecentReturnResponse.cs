namespace Minioasis.Application.Returns.Responses;

/// <summary>
/// One returned loan in the list of recent returns (brief 008, part 3, rule 6). The date-times keep Koha's offset
/// (rule 7).
/// </summary>
public sealed record RecentReturnResponse(
    string? BibliographicRecordId,
    string? Barcode,
    string? Title,
    DateTimeOffset ReturnedAt,
    DateTimeOffset DueDate,
    ReturnPersonResponse? Member);
