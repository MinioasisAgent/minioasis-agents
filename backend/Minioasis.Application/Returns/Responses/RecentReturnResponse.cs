namespace Minioasis.Application.Returns.Responses;

/// <summary>
/// One returned loan in the list of recent returns (brief 008, part 3, rule 6). The date-times keep Koha's offset
/// (rule 7). <paramref name="DaysLate"/> follows brief 044, rule 1.
/// </summary>
public sealed record RecentReturnResponse(
    string? BibliographicRecordId,
    string? Barcode,
    string? Title,
    DateTimeOffset ReturnedAt,
    DateTimeOffset DueDate,
    int DaysLate,
    ReturnPersonResponse? Patron);
