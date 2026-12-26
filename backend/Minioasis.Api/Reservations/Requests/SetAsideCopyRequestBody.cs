namespace Minioasis.Api.Reservations.Requests;

/// <summary>The body of <c>setAsideCopy</c>, the schema <c>CopyToSetAside</c> (brief 023, part 3). Application checks the barcode (CD-002).</summary>
internal sealed record SetAsideCopyRequestBody(string? Barcode);
