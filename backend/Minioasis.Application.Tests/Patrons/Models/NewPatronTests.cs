using Minioasis.Application.Patrons.Errors;
using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Minioasis.Application.Shared.Requests;
using Minioasis.Application.Tests.Patrons.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Patrons.Models;

/// <summary>
/// The rules of brief 003, part 3, for the fields of an add request: behaviors 4, 5, and 6. "A number" is a field of
/// the wrong JSON type, which Api reports as <see cref="SubmittedField.WrongType"/>.
/// </summary>
public sealed class NewPatronTests
{
    private const string Absent = "absent";
    private const string Wrong = "wrong type";
    private const string Text = "text";

    private static readonly Dictionary<string, string> CodeOf = new()
    {
        [nameof(AddPatronRequest.FirstName)] = "patrons.invalid_first_name",
        [nameof(AddPatronRequest.LastName)] = "patrons.invalid_last_name",
        [nameof(AddPatronRequest.ChineseName)] = "patrons.invalid_chinese_name",
        [nameof(AddPatronRequest.DateEnrolled)] = "patrons.invalid_date_enrolled",
        [nameof(AddPatronRequest.ExpiryDate)] = "patrons.invalid_expiry_date",
        [nameof(AddPatronRequest.PatronTypeId)] = "patrons.invalid_patron_type",
        [nameof(AddPatronRequest.GroupId)] = "patrons.invalid_group",
        [nameof(AddPatronRequest.Gender)] = "patrons.invalid_gender",
        [nameof(AddPatronRequest.Ic)] = "patrons.invalid_ic",
        [nameof(AddPatronRequest.Mobile)] = "patrons.invalid_mobile",
        [nameof(AddPatronRequest.Email)] = "patrons.invalid_email",
        [nameof(AddPatronRequest.AddressLine1)] = "patrons.invalid_address",
        [nameof(AddPatronRequest.AddressLine2)] = "patrons.invalid_address",
        [nameof(AddPatronRequest.City)] = "patrons.invalid_address",
        [nameof(AddPatronRequest.State)] = "patrons.invalid_address",
        [nameof(AddPatronRequest.Postcode)] = "patrons.invalid_address",
        [nameof(AddPatronRequest.Country)] = "patrons.invalid_address",
        [nameof(AddPatronRequest.Note)] = "patrons.invalid_note",
    };

    private static readonly Dictionary<string, int> RequiredTextMaximum = new()
    {
        [nameof(AddPatronRequest.FirstName)] = 255,
        [nameof(AddPatronRequest.LastName)] = 255,
        [nameof(AddPatronRequest.PatronTypeId)] = 10,
        [nameof(AddPatronRequest.GroupId)] = 80,
        [nameof(AddPatronRequest.Ic)] = 32,
        [nameof(AddPatronRequest.Mobile)] = 32,
    };

    private static readonly Dictionary<string, int> OptionalTextMaximum = new()
    {
        [nameof(AddPatronRequest.ChineseName)] = 255,
        [nameof(AddPatronRequest.Email)] = 254,
        [nameof(AddPatronRequest.AddressLine1)] = 255,
        [nameof(AddPatronRequest.AddressLine2)] = 255,
        [nameof(AddPatronRequest.City)] = 255,
        [nameof(AddPatronRequest.State)] = 255,
        [nameof(AddPatronRequest.Postcode)] = 32,
        [nameof(AddPatronRequest.Country)] = 255,
        [nameof(AddPatronRequest.Note)] = 1000,
    };

    public static TheoryData<string, string, string?> InvalidFields()
    {
        var data = new TheoryData<string, string, string?>();
        foreach (var (field, maximum) in RequiredTextMaximum)
        {
            data.Add(field, Absent, null);
            data.Add(field, Wrong, null);
            data.Add(field, Text, "");
            data.Add(field, Text, "   ");
            data.Add(field, Text, new string('A', maximum + 1));
        }

        foreach (var (field, maximum) in OptionalTextMaximum)
        {
            data.Add(field, Wrong, null);
            data.Add(field, Text, LongValue(field, maximum + 1));
        }

        foreach (var field in new[] { nameof(AddPatronRequest.DateEnrolled), nameof(AddPatronRequest.ExpiryDate), nameof(AddPatronRequest.Gender) })
        {
            data.Add(field, Absent, null);
            data.Add(field, Wrong, null);
            data.Add(field, Text, "");
            data.Add(field, Text, "   ");
        }

        foreach (var field in new[] { nameof(AddPatronRequest.DateEnrolled), nameof(AddPatronRequest.ExpiryDate) })
        {
            data.Add(field, Text, "2026-02-30");
            data.Add(field, Text, "04/12/2026");
            data.Add(field, Text, " 2026-12-04");
            data.Add(field, Text, "2026-12-04 ");
            data.Add(field, Text, "2026-1-04");
            data.Add(field, Text, "+2026-12-04");
            data.Add(field, Text, "２０２６-12-04");
            data.Add(field, Text, "2026-12-04T00:00:00");
        }

        data.Add(nameof(AddPatronRequest.ExpiryDate), Text, "2026-12-04");
        data.Add(nameof(AddPatronRequest.ExpiryDate), Text, "2026-12-03");
        data.Add(nameof(AddPatronRequest.Gender), Text, "M");
        data.Add(nameof(AddPatronRequest.Gender), Text, "other");
        data.Add(nameof(AddPatronRequest.Gender), Text, "Male");
        data.Add(nameof(AddPatronRequest.Gender), Text, " male ");
        data.Add(nameof(AddPatronRequest.Ic), Text, "900101-01-123!");
        data.Add(nameof(AddPatronRequest.Ic), Text, new string('a', 33));
        data.Add(nameof(AddPatronRequest.Ic), Text, "9001 01-1234");
        data.Add(nameof(AddPatronRequest.Ic), Text, "900101_01_1234");
        data.Add(nameof(AddPatronRequest.Ic), Text, "9001ı01");
        data.Add(nameof(AddPatronRequest.Ic), Text, "- -");
        data.Add(nameof(AddPatronRequest.Email), Text, "a");
        data.Add(nameof(AddPatronRequest.Email), Text, "@a");
        data.Add(nameof(AddPatronRequest.Email), Text, "a@");
        data.Add(nameof(AddPatronRequest.Email), Text, "a@b@c");
        data.Add(nameof(AddPatronRequest.Email), Text, "a b@c");
        data.Add(nameof(AddPatronRequest.Email), Text, "a b@c");
        data.Add(nameof(AddPatronRequest.Note), Text, "5 > 3");
        data.Add(nameof(AddPatronRequest.Note), Text, "a<b");
        return data;
    }

    [Theory]
    [MemberData(nameof(InvalidFields))]
    public void Behavior_04_refuses_each_invalid_field_with_the_code_of_its_row(string field, string kind, string? text)
    {
        var request = PatronRequests.With(field, Field(kind, text));

        Assert.False(NewPatron.TryCreate(request, out var patron, out var error));
        Assert.Null(patron);
        Assert.Equal(CodeOf[field], error.Code);
    }

    public static TheoryData<string, string, string?> AbsentOptionalFields()
    {
        var data = new TheoryData<string, string, string?>();
        foreach (var field in OptionalTextMaximum.Keys)
        {
            data.Add(field, Absent, null);
            data.Add(field, Text, "");
            data.Add(field, Text, "   ");
            data.Add(field, Text, "\t 　");
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AbsentOptionalFields))]
    public void Behavior_04_takes_an_optional_field_that_is_missing_null_or_white_space_as_absent(
        string field,
        string kind,
        string? text)
    {
        var request = PatronRequests.With(field, Field(kind, text));

        Assert.True(NewPatron.TryCreate(request, out var patron, out _));
        Assert.Null(OptionalValue(patron, field));
    }

    public static TheoryData<string> OptionalFields => [.. OptionalTextMaximum.Keys];

    [Theory]
    [MemberData(nameof(OptionalFields))]
    public void Behavior_04_accepts_an_optional_field_of_its_maximum_length(string field)
    {
        var value = LongValue(field, OptionalTextMaximum[field]);

        Assert.True(NewPatron.TryCreate(PatronRequests.With(field, SubmittedField.Of(value)), out var patron, out _));
        Assert.Equal(value, OptionalValue(patron, field));
    }

    public static TheoryData<string> RequiredTextFields => [.. RequiredTextMaximum.Keys];

    [Theory]
    [MemberData(nameof(RequiredTextFields))]
    public void Behavior_04_accepts_a_required_text_field_of_1_character_and_of_its_maximum_length(string field)
    {
        Assert.True(NewPatron.TryCreate(PatronRequests.With(field, SubmittedField.Of("A")), out _, out _));
        Assert.True(NewPatron.TryCreate(
            PatronRequests.With(field, SubmittedField.Of(new string('A', RequiredTextMaximum[field]))),
            out _,
            out _));
    }

    [Fact]
    public void Behavior_04_counts_a_character_as_one_utf16_code_unit()
    {
        var surrogatePairs = string.Concat(Enumerable.Repeat("😀", 128));

        Assert.Equal(256, surrogatePairs.Length);
        Assert.False(NewPatron.TryCreate(
            PatronRequests.With(nameof(AddPatronRequest.FirstName), SubmittedField.Of(surrogatePairs)),
            out _,
            out var error));
        Assert.Same(PatronErrorDefinitions.InvalidFirstName, error);
    }

    [Fact]
    public void Behavior_04_refuses_a_malformed_body_as_an_invalid_request()
    {
        Assert.False(NewPatron.TryCreate(AddPatronRequest.Malformed, out _, out var error));
        Assert.Same(PatronErrorDefinitions.InvalidRequest, error);
    }

    [Fact]
    public void Behavior_02_accepts_a_request_without_the_optional_fields()
    {
        Assert.True(NewPatron.TryCreate(PatronRequests.RequiredOnly(), out var patron, out _));

        Assert.All(OptionalTextMaximum.Keys, field => Assert.Null(OptionalValue(patron, field)));
    }

    [Fact]
    public void Behavior_01_holds_every_field_of_a_valid_request()
    {
        Assert.True(NewPatron.TryCreate(PatronRequests.Valid(), out var patron, out _));

        Assert.Equal("Mei Ling", patron.FirstName);
        Assert.Equal("Tan", patron.LastName);
        Assert.Equal("陈美玲", patron.ChineseName);
        Assert.Equal(new DateOnly(2026, 12, 4), patron.DateEnrolled);
        Assert.Equal(new DateOnly(2027, 12, 4), patron.ExpiryDate);
        Assert.Equal("M3", patron.PatronTypeId);
        Assert.Equal("FAMILY", patron.GroupId);
        Assert.Equal(PatronGender.Female, patron.Gender);
        Assert.Equal("900101011234", patron.Ic);
        Assert.Equal("012-345 6789", patron.Mobile);
        Assert.Equal("meiling@example.com", patron.Email);
        Assert.Equal("12 Jalan Example", patron.AddressLine1);
        Assert.Equal("Taman Example", patron.AddressLine2);
        Assert.Equal("Kuala Lumpur", patron.City);
        Assert.Equal("Wilayah Persekutuan", patron.State);
        Assert.Equal("50000", patron.Postcode);
        Assert.Equal("Malaysia", patron.Country);
        Assert.Equal("Prefers a phone call.", patron.Note);
    }

    [Theory]
    [InlineData("male", PatronGender.Male)]
    [InlineData("female", PatronGender.Female)]
    public void Behavior_04_accepts_the_gender_male_or_female(string text, PatronGender expected)
    {
        Assert.True(NewPatron.TryCreate(PatronRequests.With(nameof(AddPatronRequest.Gender), SubmittedField.Of(text)), out var patron, out _));
        Assert.Equal(expected, patron.Gender);
    }

    [Theory]
    [InlineData("2024-02-29", "2024-03-01")]
    [InlineData("2026-12-31", "2027-01-01")]
    [InlineData("0001-01-01", "9999-12-31")]
    public void Behavior_04_accepts_calendar_dates_with_the_expiry_date_later(string enrolled, string expiry)
    {
        var request = PatronRequests.Valid() with
        {
            DateEnrolled = SubmittedField.Of(enrolled),
            ExpiryDate = SubmittedField.Of(expiry),
        };

        Assert.True(NewPatron.TryCreate(request, out var patron, out _));
        Assert.Equal(DateOnly.ParseExact(enrolled, "yyyy-MM-dd"), patron.DateEnrolled);
        Assert.Equal(DateOnly.ParseExact(expiry, "yyyy-MM-dd"), patron.ExpiryDate);
    }

    [Theory]
    [InlineData("a@b")]
    [InlineData("first.last+tag@example.co.uk")]
    public void Behavior_04_accepts_an_email_with_one_at_sign_inside(string email)
    {
        Assert.True(NewPatron.TryCreate(PatronRequests.With(nameof(AddPatronRequest.Email), SubmittedField.Of(email)), out var patron, out _));
        Assert.Equal(email, patron.Email);
    }

    [Fact]
    public void Behavior_04_accepts_a_note_with_other_special_characters()
    {
        const string note = "R&D, 50% \"off\"; call 5-6pm\nsecond line";

        Assert.True(NewPatron.TryCreate(PatronRequests.With(nameof(AddPatronRequest.Note), SubmittedField.Of(note)), out var patron, out _));
        Assert.Equal(note, patron.Note);
    }

    [Fact]
    public void Behavior_05_names_the_field_that_is_earlier_in_the_table_when_two_are_invalid()
    {
        var request = PatronRequests.Valid() with
        {
            Note = SubmittedField.Of("<b>"),
            Gender = SubmittedField.Of("x"),
            Mobile = SubmittedField.Absent,
        };

        Assert.False(NewPatron.TryCreate(request, out _, out var error));
        Assert.Same(PatronErrorDefinitions.InvalidGender, error);
    }

    public static TheoryData<string, string> EarlierAndLaterFields()
    {
        var order = new[]
        {
            nameof(AddPatronRequest.FirstName), nameof(AddPatronRequest.LastName), nameof(AddPatronRequest.ChineseName),
            nameof(AddPatronRequest.DateEnrolled), nameof(AddPatronRequest.ExpiryDate), nameof(AddPatronRequest.PatronTypeId),
            nameof(AddPatronRequest.GroupId), nameof(AddPatronRequest.Gender), nameof(AddPatronRequest.Ic),
            nameof(AddPatronRequest.Mobile), nameof(AddPatronRequest.Email), nameof(AddPatronRequest.AddressLine1),
            nameof(AddPatronRequest.Note),
        };
        var data = new TheoryData<string, string>();
        for (var index = 0; index < order.Length - 1; index++)
        {
            data.Add(order[index], order[index + 1]);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(EarlierAndLaterFields))]
    public void Behavior_05_checks_the_fields_in_the_order_of_the_table(string earlier, string later)
    {
        var request = PatronRequests.With(PatronRequests.With(earlier, SubmittedField.WrongType), later, SubmittedField.WrongType);

        Assert.False(NewPatron.TryCreate(request, out _, out var error));
        Assert.Equal(CodeOf[earlier], error.Code);
    }

    [Fact]
    public void Behavior_05_checks_the_body_before_every_field()
    {
        var request = AddPatronRequest.Malformed with
        {
            FirstName = SubmittedField.WrongType
        };

        Assert.False(NewPatron.TryCreate(request, out _, out var error));
        Assert.Same(PatronErrorDefinitions.InvalidRequest, error);
    }

    [Fact]
    public void Behavior_06_removes_the_white_space_around_each_text_field()
    {
        var request = PatronRequests.Valid() with
        {
            FirstName = SubmittedField.Of("  Mei Ling  "),
            LastName = SubmittedField.Of("\tTan\n"),
            ChineseName = SubmittedField.Of("　陈美玲　"),
            PatronTypeId = SubmittedField.Of(" M3 "),
            GroupId = SubmittedField.Of(" FAMILY "),
            Mobile = SubmittedField.Of(" 012 "),
            Email = SubmittedField.Of(" a@b.c "),
            AddressLine1 = SubmittedField.Of(" 1 "),
            AddressLine2 = SubmittedField.Of(" 2 "),
            City = SubmittedField.Of(" C "),
            State = SubmittedField.Of(" S "),
            Postcode = SubmittedField.Of(" 5 "),
            Country = SubmittedField.Of(" M "),
            Note = SubmittedField.Of(" N "),
        };

        Assert.True(NewPatron.TryCreate(request, out var patron, out _));

        Assert.Equal("Mei Ling", patron.FirstName);
        Assert.Equal("Tan", patron.LastName);
        Assert.Equal("陈美玲", patron.ChineseName);
        Assert.Equal("M3", patron.PatronTypeId);
        Assert.Equal("FAMILY", patron.GroupId);
        Assert.Equal("012", patron.Mobile);
        Assert.Equal("a@b.c", patron.Email);
        Assert.Equal(["1", "2", "C", "S", "5", "M"], [patron.AddressLine1, patron.AddressLine2, patron.City, patron.State, patron.Postcode, patron.Country]);
        Assert.Equal("N", patron.Note);
    }

    [Fact]
    public void Behavior_06_checks_the_length_after_the_white_space_is_removed()
    {
        var request = PatronRequests.With(nameof(AddPatronRequest.PatronTypeId), SubmittedField.Of("  " + new string('A', 10) + "  "));

        Assert.True(NewPatron.TryCreate(request, out var patron, out _));
        Assert.Equal(new string('A', 10), patron.PatronTypeId);
    }

    [Theory]
    [InlineData("900101-01-1234", "900101011234")]
    [InlineData("s 1234567 a", "S1234567A")]
    [InlineData("  a1-b2  ", "A1B2")]
    [InlineData("--x--", "X")]
    public void Behavior_06_normalizes_the_ic(string text, string expected)
    {
        Assert.True(NewPatron.TryCreate(PatronRequests.With(nameof(AddPatronRequest.Ic), SubmittedField.Of(text)), out var patron, out _));
        Assert.Equal(expected, patron.Ic);
    }

    [Fact]
    public void Behavior_06_checks_the_length_of_the_ic_after_it_is_normalized()
    {
        var thirtyTwo = string.Join("-", Enumerable.Repeat("ABCD", 8));

        Assert.True(NewPatron.TryCreate(PatronRequests.With(nameof(AddPatronRequest.Ic), SubmittedField.Of(thirtyTwo)), out var patron, out _));
        Assert.Equal(32, patron.Ic.Length);
    }

    private static SubmittedField Field(string kind, string? text) => kind switch
    {
        Absent => SubmittedField.Absent,
        Wrong => SubmittedField.WrongType,
        _ => SubmittedField.Of(text!),
    };

    /// <summary>A valid value of the given length: for the email, one with an @ inside.</summary>
    private static string LongValue(string field, int length) =>
        field == nameof(AddPatronRequest.Email)
            ? "a@" + new string('b', length - 2)
            : new string('x', length);

    private static string? OptionalValue(NewPatron patron, string field) => field switch
    {
        nameof(AddPatronRequest.ChineseName) => patron.ChineseName,
        nameof(AddPatronRequest.Email) => patron.Email,
        nameof(AddPatronRequest.AddressLine1) => patron.AddressLine1,
        nameof(AddPatronRequest.AddressLine2) => patron.AddressLine2,
        nameof(AddPatronRequest.City) => patron.City,
        nameof(AddPatronRequest.State) => patron.State,
        nameof(AddPatronRequest.Postcode) => patron.Postcode,
        nameof(AddPatronRequest.Country) => patron.Country,
        nameof(AddPatronRequest.Note) => patron.Note,
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, "Not an optional field."),
    };
}
