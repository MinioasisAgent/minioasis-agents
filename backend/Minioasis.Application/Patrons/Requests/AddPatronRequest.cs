namespace Minioasis.Application.Patrons.Requests;

/// <summary>
/// The input to add patron: the fields of the form as the client sent them, not yet validated. A field is
/// <c>null</c> when it is missing or null. An edit reads its body into the same fields, without
/// <see cref="PatronTypeId"/> (brief 028, part 3).
/// </summary>
public sealed record AddPatronRequest
{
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

    public string? PatronTypeId
    {
        get; init;
    }

    public string? Gender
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
}
