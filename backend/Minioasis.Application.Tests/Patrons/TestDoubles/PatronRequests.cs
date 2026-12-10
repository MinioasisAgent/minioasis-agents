using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Shared.Requests;

namespace Minioasis.Application.Tests.Patrons.TestDoubles;

/// <summary>
/// Requests of add patron that tests change one field of.
/// </summary>
internal static class PatronRequests
{
    /// <summary>A request in which every field, optional ones included, is valid.</summary>
    public static AddPatronRequest Valid() => new()
    {
        FirstName = SubmittedField.Of("Mei Ling"),
        LastName = SubmittedField.Of("Tan"),
        ChineseName = SubmittedField.Of("陈美玲"),
        DateEnrolled = SubmittedField.Of("2026-12-04"),
        ExpiryDate = SubmittedField.Of("2027-12-04"),
        PatronTypeId = SubmittedField.Of("M3"),
        GroupId = SubmittedField.Of("FAMILY"),
        Gender = SubmittedField.Of("female"),
        Ic = SubmittedField.Of("900101-01-1234"),
        Mobile = SubmittedField.Of("012-345 6789"),
        Email = SubmittedField.Of("meiling@example.com"),
        AddressLine1 = SubmittedField.Of("12 Jalan Example"),
        AddressLine2 = SubmittedField.Of("Taman Example"),
        City = SubmittedField.Of("Kuala Lumpur"),
        State = SubmittedField.Of("Wilayah Persekutuan"),
        Postcode = SubmittedField.Of("50000"),
        Country = SubmittedField.Of("Malaysia"),
        Note = SubmittedField.Of("Prefers a phone call."),
    };

    /// <summary>A valid request without any of the optional fields.</summary>
    public static AddPatronRequest RequiredOnly() => Valid() with
    {
        ChineseName = SubmittedField.Absent,
        Email = SubmittedField.Absent,
        AddressLine1 = SubmittedField.Absent,
        AddressLine2 = SubmittedField.Absent,
        City = SubmittedField.Absent,
        State = SubmittedField.Absent,
        Postcode = SubmittedField.Absent,
        Country = SubmittedField.Absent,
        Note = SubmittedField.Absent,
    };

    /// <summary>The valid request with one field replaced, by the name of its property.</summary>
    public static AddPatronRequest With(string field, SubmittedField value) => With(Valid(), field, value);

    public static AddPatronRequest With(AddPatronRequest request, string field, SubmittedField value) => field switch
    {
        nameof(AddPatronRequest.FirstName) => request with { FirstName = value },
        nameof(AddPatronRequest.LastName) => request with { LastName = value },
        nameof(AddPatronRequest.ChineseName) => request with { ChineseName = value },
        nameof(AddPatronRequest.DateEnrolled) => request with { DateEnrolled = value },
        nameof(AddPatronRequest.ExpiryDate) => request with { ExpiryDate = value },
        nameof(AddPatronRequest.PatronTypeId) => request with { PatronTypeId = value },
        nameof(AddPatronRequest.GroupId) => request with { GroupId = value },
        nameof(AddPatronRequest.Gender) => request with { Gender = value },
        nameof(AddPatronRequest.Ic) => request with { Ic = value },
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
