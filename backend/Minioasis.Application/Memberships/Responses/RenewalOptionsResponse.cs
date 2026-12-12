namespace Minioasis.Application.Memberships.Responses;

/// <summary>
/// The renewal choices of a patron's membership (brief 029, part 3, <c>listRenewalOptions</c>).
/// </summary>
/// <param name="LastTermPatronTypeId">
/// The booked type, or the current type when none is booked. While a type is booked, only it can be chosen (rule 8).
/// </param>
/// <param name="Options">One entry for each usable patron type, in the order of the patron type list.</param>
public sealed record RenewalOptionsResponse(string LastTermPatronTypeId, IReadOnlyList<RenewalOptionResponse> Options);
