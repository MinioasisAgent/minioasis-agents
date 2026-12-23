namespace Minioasis.Application.Patrons.Requests;

/// <summary>
/// The fields of the advanced patron search as the client sent them, each a string or <c>null</c>, not yet validated
/// (brief 025, part 3, <c>PatronAdvancedSearch</c>), and <see cref="Terminated"/> (brief 042, part 3).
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

    public string? IdNumber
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

    /// <summary><c>true</c> for only terminated patrons; <c>false</c> and <c>null</c> are not filled (brief 042, part 3).</summary>
    public bool? Terminated
    {
        get; init;
    }
}
