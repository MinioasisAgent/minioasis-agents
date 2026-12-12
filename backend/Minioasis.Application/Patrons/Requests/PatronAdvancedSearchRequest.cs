namespace Minioasis.Application.Patrons.Requests;

/// <summary>
/// The fields of the advanced patron search as the client sent them, each a string or <c>null</c>, not yet validated
/// (brief 025, part 3, <c>PatronAdvancedSearch</c>).
/// </summary>
public sealed record PatronAdvancedSearchRequest
{
    public string? CardNumber
    {
        get; init;
    }

    public string? FirstName
    {
        get; init;
    }

    public string? LastName
    {
        get; init;
    }

    public string? ChineseName
    {
        get; init;
    }

    public string? Ic
    {
        get; init;
    }

    public string? Mobile
    {
        get; init;
    }

    public string? Email
    {
        get; init;
    }

    public string? AddressLine1
    {
        get; init;
    }

    public string? AddressLine2
    {
        get; init;
    }

    public string? City
    {
        get; init;
    }

    public string? State
    {
        get; init;
    }

    public string? Postcode
    {
        get; init;
    }

    public string? Country
    {
        get; init;
    }

    public string? Note
    {
        get; init;
    }

    public string? PatronTypeId
    {
        get; init;
    }

    public string? GroupId
    {
        get; init;
    }

    public string? Gender
    {
        get; init;
    }

    public string? DateEnrolledFrom
    {
        get; init;
    }

    public string? DateEnrolledTo
    {
        get; init;
    }

    public string? ExpiryDateFrom
    {
        get; init;
    }

    public string? ExpiryDateTo
    {
        get; init;
    }
}
