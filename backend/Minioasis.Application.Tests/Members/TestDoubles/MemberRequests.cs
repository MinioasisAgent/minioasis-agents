using Minioasis.Application.Members.Requests;
using Minioasis.Application.Shared.Requests;

namespace Minioasis.Application.Tests.Members.TestDoubles;

/// <summary>
/// Requests of add member that tests change one field of.
/// </summary>
internal static class MemberRequests
{
    /// <summary>A request in which every field, optional ones included, is valid.</summary>
    public static AddMemberRequest Valid() => new()
    {
        FirstName = SubmittedField.Of("Mei Ling"),
        LastName = SubmittedField.Of("Tan"),
        ChineseName = SubmittedField.Of("陈美玲"),
        DateEnrolled = SubmittedField.Of("2026-12-04"),
        ExpiryDate = SubmittedField.Of("2027-12-04"),
        MemberTypeId = SubmittedField.Of("M3"),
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
    public static AddMemberRequest RequiredOnly() => Valid() with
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
    public static AddMemberRequest With(string field, SubmittedField value) => With(Valid(), field, value);

    public static AddMemberRequest With(AddMemberRequest request, string field, SubmittedField value) => field switch
    {
        nameof(AddMemberRequest.FirstName) => request with { FirstName = value },
        nameof(AddMemberRequest.LastName) => request with { LastName = value },
        nameof(AddMemberRequest.ChineseName) => request with { ChineseName = value },
        nameof(AddMemberRequest.DateEnrolled) => request with { DateEnrolled = value },
        nameof(AddMemberRequest.ExpiryDate) => request with { ExpiryDate = value },
        nameof(AddMemberRequest.MemberTypeId) => request with { MemberTypeId = value },
        nameof(AddMemberRequest.GroupId) => request with { GroupId = value },
        nameof(AddMemberRequest.Gender) => request with { Gender = value },
        nameof(AddMemberRequest.Ic) => request with { Ic = value },
        nameof(AddMemberRequest.Mobile) => request with { Mobile = value },
        nameof(AddMemberRequest.Email) => request with { Email = value },
        nameof(AddMemberRequest.AddressLine1) => request with { AddressLine1 = value },
        nameof(AddMemberRequest.AddressLine2) => request with { AddressLine2 = value },
        nameof(AddMemberRequest.City) => request with { City = value },
        nameof(AddMemberRequest.State) => request with { State = value },
        nameof(AddMemberRequest.Postcode) => request with { Postcode = value },
        nameof(AddMemberRequest.Country) => request with { Country = value },
        nameof(AddMemberRequest.Note) => request with { Note = value },
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, "No such field."),
    };
}
