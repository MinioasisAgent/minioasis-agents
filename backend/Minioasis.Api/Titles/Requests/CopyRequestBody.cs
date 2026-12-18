namespace Minioasis.Api.Titles.Requests;

/// <summary>
/// The body of <c>addCopy</c> and <c>updateCopy</c>, the contract's <c>NewCopy</c>. Application applies every rule of
/// brief 013, part 3, brief 031, rule 1, and brief 032, part 3 (CD-002).
/// </summary>
internal sealed record CopyRequestBody(string? Barcode, string? ShelfMark, string? SourceId, decimal? Price);
