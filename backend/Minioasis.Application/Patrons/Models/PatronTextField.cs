namespace Minioasis.Application.Patrons.Models;

/// <summary>The text fields of the advanced patron search that match by words (brief 025, part 2, step 6).</summary>
public enum PatronTextField
{
    FirstName = 1,
    LastName,
    ChineseName,
    IdNumber,
    Mobile,
    Email,
    AddressLine1,
    AddressLine2,
    City,
    State,
    Postcode,
    Country,
    Note,
}
