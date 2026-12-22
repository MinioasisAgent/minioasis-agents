namespace Minioasis.Api.Loans.Requests;

/// <summary>
/// The body <c>NewLoan</c> of checking out a book: <c>{"barcode": "…", "checkOutAnyway": true}</c> (brief 007, part 3;
/// brief 045, part 3). Application removes the white space from the barcode and checks its length (CD-002). A missing
/// <c>checkOutAnyway</c> is <c>false</c>; a value that is not a JSON boolean, <c>null</c> included, cannot be read, and
/// Api answers it with <c>invalid_request</c> (<see cref="Shared.Requests.JsonRequestBodyExtensions"/>).
/// </summary>
internal sealed record CheckOutBookRequestBody(string? Barcode, bool CheckOutAnyway = false);
