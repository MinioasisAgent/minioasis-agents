namespace Minioasis.Application.Fines.Responses;

/// <summary>A book on loan whose due date has passed, with the estimate of its fine (brief 022, part 3, rule 7).</summary>
public sealed record LateBookResponse(
    string ItemId,
    string? BibliographicRecordId,
    string? Title,
    string? Barcode,
    DateOnly DueDate,
    int DaysLate,
    decimal EstimatedFine);
