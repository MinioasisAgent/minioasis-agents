namespace Minioasis.Api.Patrons.Requests;

/// <summary>
/// The body of <c>updatePatron</c>, the contract's <c>PatronUpdate</c>: the fields of an add without the patron type
/// (brief 028, part 3), so that a body that holds <c>patronTypeId</c> is refused. Application checks each field (CD-002).
/// </summary>
internal sealed record PatronUpdateRequestBody(
    string? FirstName,
    string? LastName,
    string? ChineseName,
    string? Gender,
    string? IdNumber,
    string? Mobile,
    string? Email,
    string? AddressLine1,
    string? AddressLine2,
    string? City,
    string? State,
    string? Postcode,
    string? Country,
    string? Note);
