using Minioasis.Application.Patrons.Requests;

namespace Minioasis.Application.Tests.Patrons.TestDoubles;

/// <summary>
/// Requests of add patron that tests change one field of.
/// </summary>
internal static class PatronRequests
{
    /// <summary>A request in which every field, optional ones included, is valid.</summary>
    public static AddPatronRequest Valid() => new()
    {
        FirstName = "Mei Ling",
        LastName = "Tan",
        ChineseName = "陈美玲",
        PatronTypeId = "M3",
        Gender = "female",
        IdNumber = "900101-01-1234",
        Mobile = "012-345 6789",
        Email = "meiling@example.com",
        AddressLine1 = "12 Jalan Example",
        AddressLine2 = "Taman Example",
        City = "Kuala Lumpur",
        State = "Wilayah Persekutuan",
        Postcode = "50000",
        Country = "Malaysia",
        Note = "Prefers a phone call.",
    };

    /// <summary>A valid request without any of the optional fields.</summary>
    public static AddPatronRequest RequiredOnly() => Valid() with
    {
        ChineseName = null,
        Email = null,
        AddressLine1 = null,
        AddressLine2 = null,
        City = null,
        State = null,
        Postcode = null,
        Country = null,
        Note = null,
    };

    /// <summary>The valid request with one field replaced, by the name of its property.</summary>
    public static AddPatronRequest With(string field, string? value) => With(Valid(), field, value);

    public static AddPatronRequest With(AddPatronRequest request, string field, string? value) => field switch
    {
        nameof(AddPatronRequest.FirstName) => request with { FirstName = value },
        nameof(AddPatronRequest.LastName) => request with { LastName = value },
        nameof(AddPatronRequest.ChineseName) => request with { ChineseName = value },
        nameof(AddPatronRequest.PatronTypeId) => request with { PatronTypeId = value },
        nameof(AddPatronRequest.Gender) => request with { Gender = value },
        nameof(AddPatronRequest.IdNumber) => request with { IdNumber = value },
        nameof(AddPatronRequest.Mobile) => request with { Mobile = value },
        nameof(AddPatronRequest.Email) => request with { Email = value },
        nameof(AddPatronRequest.AddressLine1) => request with { AddressLine1 = value },
        nameof(AddPatronRequest.AddressLine2) => request with { AddressLine2 = value },
        nameof(AddPatronRequest.City) => request with { City = value },
        nameof(AddPatronRequest.State) => request with { State = value },
        nameof(AddPatronRequest.Postcode) => request with { Postcode = value },
        nameof(AddPatronRequest.Country) => request with { Country = value },
        nameof(AddPatronRequest.Note) => request with { Note = value },
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, "No such field."),
    };
}
