using Minioasis.Application.Returns.Responses;

namespace Minioasis.Application.Reservations.Responses;

/// <summary>
/// A copy that the library system has set aside (brief 023, part 2, step 12): the schema <c>SetAsideCopy</c>.
/// </summary>
/// <param name="Barcode">The barcode, without the white space around it.</param>
/// <param name="Patron">The patron for whom the copy is set aside, or <c>null</c> when the library system's answer names none.</param>
public sealed record SetAsideCopyResponse(string Barcode, ReturnPersonResponse? Patron);
