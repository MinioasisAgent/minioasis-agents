using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Shared.Requests;
using Minioasis.Koha.Tests.Shared.TestDoubles;
using System.Net;
using System.Text.Json;
using Xunit;

namespace Minioasis.Koha.Tests.Patrons.TestDoubles;

/// <summary>
/// Patrons to add, and Koha's answers about patrons, as the test Koha (26.11) sends them.
/// </summary>
internal static class KohaPatrons
{
    /// <summary>A request in which every field, optional ones included, is valid.</summary>
    public static AddPatronRequest Valid() => new()
    {
        FirstName = SubmittedField.Of("Mei Ling"),
        LastName = SubmittedField.Of("Tan"),
        ChineseName = SubmittedField.Of("陈美玲"),
        PatronTypeId = SubmittedField.Of("M3"),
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

    public static NewPatron NewPatron(AddPatronRequest? request = null)
    {
        Assert.True(
            Application.Patrons.Models.NewPatron.TryCreate(request ?? Valid(), out var patron, out var error),
            $"The test request is not valid: {error?.Code}.");
        return patron;
    }

    /// <summary>The fields of an edit: those of <see cref="Valid"/>, or of <paramref name="request"/>.</summary>
    public static PatronDetails Details(AddPatronRequest? request = null)
    {
        Assert.True(
            PatronDetails.TryCreate(request ?? Valid(), out var details, out var error),
            $"The test request is not valid: {error?.Code}.");
        return details;
    }

    /// <summary>A membership far from the day the test runs, as the add sends it.</summary>
    public static PatronMembership Membership { get; } = new(new DateOnly(1987, 3, 29), new DateOnly(2093, 11, 17));

    public static PatronId Id(int value)
    {
        Assert.True(PatronId.TryCreate(value, out var id));
        return id;
    }

    /// <summary>Koha's answer to a create, with the fields that the test Koha sends and that Minioasis ignores.</summary>
    public static HttpResponseMessage Created(
        int patronId = 51,
        string? cardNumber = "123",
        string? firstName = "Mei Ling",
        string? lastName = "Tan") =>
        KohaResponses.Json(HttpStatusCode.Created, CreatedJson(patronId, cardNumber, firstName, lastName));

    public static string CreatedJson(int patronId, string? cardNumber, string? firstName, string? lastName) =>
        JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["patron_id"] = patronId,
            ["cardnumber"] = cardNumber,
            ["firstname"] = firstName,
            ["surname"] = lastName,
            ["category_id"] = "M3",
            ["library_id"] = KohaTestHost.LibraryId,
            ["self_renewal_available"] = 0,
            ["autorenew_checkouts"] = true,
            ["check_previous_checkout"] = "inherit",
            ["expired"] = false,
            ["anonymized"] = false,
            ["restricted"] = false,
        });

    /// <summary>Koha's answer to a read with <c>x-koha-embed: extended_attributes</c>, holding every field.</summary>
    public static Dictionary<string, object?> FullPatron(int patronId = 51) => new()
    {
        ["patron_id"] = patronId,
        ["cardnumber"] = "123",
        ["firstname"] = "Mei Ling",
        ["surname"] = "Tan",
        ["other_name"] = "陈美玲",
        ["date_enrolled"] = "2026-12-04",
        ["expiry_date"] = "2027-12-04",
        ["expired"] = false,
        ["category_id"] = "M3",
        ["statistics_1"] = "FAMILY",
        ["gender"] = "F",
        ["phone"] = "012-345 6789",
        ["email"] = "meiling@example.com",
        ["address"] = "12 Jalan Example",
        ["address2"] = "Taman Example",
        ["city"] = "Kuala Lumpur",
        ["state"] = "Wilayah Persekutuan",
        ["postal_code"] = "50000",
        ["country"] = "Malaysia",
        ["staff_notes"] = "Prefers a phone call.",
        ["library_id"] = KohaTestHost.LibraryId,
        ["userid"] = "mo-00112233445566778899aabbccddeeff",
        ["self_renewal_available"] = 0,
        ["check_previous_checkout"] = "inherit",
        ["extended_attributes"] = new object[]
        {
            new Dictionary<string, object?> { ["extended_attribute_id"] = 7, ["type"] = "IC", ["value"] = "900101011234" },
        },
    };

    /// <summary>
    /// A card number for the tests of behavior 18 that a log line cannot hold by chance: a number of a few digits,
    /// such as 123, also occurs in an elapsed time that the HTTP client logs.
    /// </summary>
    public const string DistinctiveCardNumber = "80417263950318";

    /// <summary>The IC of <see cref="Distinctive"/> after Application removed its hyphens and made it upper case.</summary>
    public const string DistinctiveIc = "ZQX18IC907315";

    /// <summary>
    /// A valid request for the tests of behavior 18, whose every searched value is one that a log line cannot hold by
    /// chance. Each text holds the marker <c>Zqx18</c>; the patron type and the gender are codes that the tests do not
    /// search for. <see cref="Membership"/> holds dates far from the day the test runs.
    /// </summary>
    public static AddPatronRequest Distinctive() => new()
    {
        FirstName = SubmittedField.Of("Zqx18FirstName"),
        LastName = SubmittedField.Of("Zqx18LastName"),
        ChineseName = SubmittedField.Of("Zqx18陈美玲"),
        PatronTypeId = SubmittedField.Of("M3"),
        Gender = SubmittedField.Of("female"),
        Ic = SubmittedField.Of("Zqx18-Ic-907315"),
        Mobile = SubmittedField.Of("Zqx18 Mobile 6127"),
        Email = SubmittedField.Of("zqx18.email@zqx18.example"),
        AddressLine1 = SubmittedField.Of("Zqx18 Address One"),
        AddressLine2 = SubmittedField.Of("Zqx18 Address Two"),
        City = SubmittedField.Of("Zqx18City"),
        State = SubmittedField.Of("Zqx18State"),
        Postcode = SubmittedField.Of("Zqx18Postcode"),
        Country = SubmittedField.Of("Zqx18Country"),
        Note = SubmittedField.Of("Zqx18 Note"),
    };

    /// <summary>Every value of <see cref="Distinctive"/> and of <see cref="DistinctivePatron"/> that a log must not hold.</summary>
    public static readonly string[] DistinctiveValues =
    [
        "Zqx18", "陈美玲", "1987-03-29", "2093-11-17", "Zqx18-Ic-907315", DistinctiveIc, "zqx18.email@zqx18.example",
        DistinctiveCardNumber,
    ];

    /// <summary>
    /// Koha's answer to a read for the tests of behavior 18, holding every field with the values of
    /// <see cref="Distinctive"/>; the fields that Minioasis ignores hold the marker too. The gender is a code of
    /// one letter that the tests do not search for.
    /// </summary>
    public static Dictionary<string, object?> DistinctivePatron(int patronId) => new()
    {
        ["patron_id"] = patronId,
        ["cardnumber"] = DistinctiveCardNumber,
        ["firstname"] = "Zqx18FirstName",
        ["surname"] = "Zqx18LastName",
        ["other_name"] = "Zqx18陈美玲",
        ["date_enrolled"] = "1987-03-29",
        ["expiry_date"] = "2093-11-17",
        ["expired"] = false,
        ["category_id"] = "Zqx18Type",
        ["statistics_1"] = "Zqx18Group",
        ["gender"] = "F",
        ["phone"] = "Zqx18 Mobile 6127",
        ["email"] = "zqx18.email@zqx18.example",
        ["address"] = "Zqx18 Address One",
        ["address2"] = "Zqx18 Address Two",
        ["city"] = "Zqx18City",
        ["state"] = "Zqx18State",
        ["postal_code"] = "Zqx18Postcode",
        ["country"] = "Zqx18Country",
        ["staff_notes"] = "Zqx18 Note",
        ["library_id"] = "Zqx18Library",
        ["userid"] = "mo-zqx18userid",
        ["self_renewal_available"] = 0,
        ["check_previous_checkout"] = "Zqx18Inherit",
        ["extended_attributes"] = new object[]
        {
            new Dictionary<string, object?> { ["extended_attribute_id"] = 7, ["type"] = "IC", ["value"] = DistinctiveIc },
        },
    };

    public static HttpResponseMessage Patron(Dictionary<string, object?> fields) =>
        KohaResponses.Json(HttpStatusCode.OK, JsonSerializer.Serialize(fields));

    public static HttpResponseMessage PatronNotFound() =>
        KohaResponses.Json(HttpStatusCode.NotFound, """{"error":"Patron not found","error_code":"not_found"}""");

    /// <summary>Koha's answer to a recorded payment, an account line as the test Koha sends it.</summary>
    public static HttpResponseMessage PaymentRecorded() =>
        KohaResponses.Json(
            HttpStatusCode.Created,
            """{"account_line_id":91,"amount":-30,"amount_outstanding":0,"credit_type":"PAYMENT","library_id":"MAIN","patron_id":51,"status":null,"timestamp":"2026-12-04T10:00:00+08:00"}""");

    /// <summary>Koha's answer to a duplicate IC; its text repeats the IC, as the test Koha's does.</summary>
    public static HttpResponseMessage IcNotUnique() =>
        KohaResponses.Json(
            HttpStatusCode.BadRequest,
            """{"error":"Your action breaks a unique constraint on the attribute. type=IC value=900101011234","error_code":"attribute_not_unique"}""");
}
