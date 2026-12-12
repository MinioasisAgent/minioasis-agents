using Minioasis.Api.Shared.Requests;
using Minioasis.Application.Patrons.Requests;

namespace Minioasis.Api.Patrons.Requests;

/// <summary>
/// Converts the body of <c>searchPatrons</c> into the request of the use case (brief 006, part 3; brief 016, part 3;
/// brief 025, part 3), as <see cref="JsonSearchRequestBody"/> reads it.
/// </summary>
internal static class JsonSearchPatronsRequestMapper
{
    /// <summary>The fields of <c>PatronAdvancedSearch</c> in the contract.</summary>
    private static readonly IReadOnlySet<string> AdvancedNames = new HashSet<string>(StringComparer.Ordinal)
    {
        "cardNumber", "firstName", "lastName", "chineseName", "ic", "mobile", "email", "addressLine1", "addressLine2",
        "city", "state", "postcode", "country", "note", "patronTypeId", "groupId", "gender", "dateEnrolledFrom",
        "dateEnrolledTo", "expiryDateFrom", "expiryDateTo",
    };

    /// <summary>Reads the body; a body that <see cref="JsonSearchRequestBody"/> refuses gives <see cref="SearchPatronsRequest.Malformed"/>.</summary>
    public static async Task<SearchPatronsRequest> ReadAsync(HttpRequest request, CancellationToken cancellationToken) =>
        await JsonSearchRequestBody.ReadAsync(request, AdvancedNames, cancellationToken) is { } body
            ? new SearchPatronsRequest(body.Text, body.Page, body.PageSize, body.Advanced is { } fields ? Advanced(fields) : null)
            : SearchPatronsRequest.Malformed;

    private static PatronAdvancedSearchRequest Advanced(IReadOnlyDictionary<string, string?> fields) =>
        new()
        {
            CardNumber = fields.GetValueOrDefault("cardNumber"),
            FirstName = fields.GetValueOrDefault("firstName"),
            LastName = fields.GetValueOrDefault("lastName"),
            ChineseName = fields.GetValueOrDefault("chineseName"),
            Ic = fields.GetValueOrDefault("ic"),
            Mobile = fields.GetValueOrDefault("mobile"),
            Email = fields.GetValueOrDefault("email"),
            AddressLine1 = fields.GetValueOrDefault("addressLine1"),
            AddressLine2 = fields.GetValueOrDefault("addressLine2"),
            City = fields.GetValueOrDefault("city"),
            State = fields.GetValueOrDefault("state"),
            Postcode = fields.GetValueOrDefault("postcode"),
            Country = fields.GetValueOrDefault("country"),
            Note = fields.GetValueOrDefault("note"),
            PatronTypeId = fields.GetValueOrDefault("patronTypeId"),
            GroupId = fields.GetValueOrDefault("groupId"),
            Gender = fields.GetValueOrDefault("gender"),
            DateEnrolledFrom = fields.GetValueOrDefault("dateEnrolledFrom"),
            DateEnrolledTo = fields.GetValueOrDefault("dateEnrolledTo"),
            ExpiryDateFrom = fields.GetValueOrDefault("expiryDateFrom"),
            ExpiryDateTo = fields.GetValueOrDefault("expiryDateTo"),
        };
}
