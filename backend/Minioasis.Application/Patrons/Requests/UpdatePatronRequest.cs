namespace Minioasis.Application.Patrons.Requests;

/// <summary>
/// The input to edit a patron (brief 009, part 3): the patron's Koha number from the address, and the fields of the
/// body, which are those of an add request without the patron type (brief 028, part 3). Neither is validated yet.
/// </summary>
public sealed record UpdatePatronRequest(string? Id, AddPatronRequest Fields);
