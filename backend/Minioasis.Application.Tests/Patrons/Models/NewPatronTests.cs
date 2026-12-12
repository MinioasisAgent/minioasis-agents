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
        [nameof(AddPatronRequest.PatronTypeId)] = "patrons.invalid_patron_type",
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

        data.Add(nameof(AddPatronRequest.Gender), Absent, null);
        data.Add(nameof(AddPatronRequest.Gender), Wrong, null);
        data.Add(nameof(AddPatronRequest.Gender), Text, "");
        data.Add(nameof(AddPatronRequest.Gender), Text, "   ");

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

        Assert.Equal("Mei Ling", patron.Details.FirstName);
        Assert.Equal("Tan", patron.Details.LastName);
        Assert.Equal("陈美玲", patron.Details.ChineseName);
        Assert.Equal("M3", patron.PatronTypeId);
        Assert.Equal(PatronGender.Female, patron.Details.Gender);
        Assert.Equal("900101011234", patron.Details.Ic);
        Assert.Equal("012-345 6789", patron.Details.Mobile);
        Assert.Equal("meiling@example.com", patron.Details.Email);
        Assert.Equal("12 Jalan Example", patron.Details.AddressLine1);
        Assert.Equal("Taman Example", patron.Details.AddressLine2);
        Assert.Equal("Kuala Lumpur", patron.Details.City);
        Assert.Equal("Wilayah Persekutuan", patron.Details.State);
        Assert.Equal("50000", patron.Details.Postcode);
        Assert.Equal("Malaysia", patron.Details.Country);
        Assert.Equal("Prefers a phone call.", patron.Details.Note);
    }

    [Theory]
    [InlineData("male", PatronGender.Male)]
    [InlineData("female", PatronGender.Female)]
    public void Behavior_04_accepts_the_gender_male_or_female(string text, PatronGender expected)
    {
        Assert.True(NewPatron.TryCreate(PatronRequests.With(nameof(AddPatronRequest.Gender), SubmittedField.Of(text)), out var patron, out _));
        Assert.Equal(expected, patron.Details.Gender);
    }

    [Theory]
    [InlineData("a@b")]
    [InlineData("first.last+tag@example.co.uk")]
    public void Behavior_04_accepts_an_email_with_one_at_sign_inside(string email)
    {
        Assert.True(NewPatron.TryCreate(PatronRequests.With(nameof(AddPatronRequest.Email), SubmittedField.Of(email)), out var patron, out _));
        Assert.Equal(email, patron.Details.Email);
    }

    [Fact]
    public void Behavior_04_accepts_a_note_with_other_special_characters()
    {
        const string note = "R&D, 50% \"off\"; call 5-6pm\nsecond line";

        Assert.True(NewPatron.TryCreate(PatronRequests.With(nameof(AddPatronRequest.Note), SubmittedField.Of(note)), out var patron, out _));
        Assert.Equal(note, patron.Details.Note);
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
            nameof(AddPatronRequest.PatronTypeId), nameof(AddPatronRequest.Gender), nameof(AddPatronRequest.Ic),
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

        Assert.Equal("Mei Ling", patron.Details.FirstName);
        Assert.Equal("Tan", patron.Details.LastName);
        Assert.Equal("陈美玲", patron.Details.ChineseName);
        Assert.Equal("M3", patron.PatronTypeId);
        Assert.Equal("012", patron.Details.Mobile);
        Assert.Equal("a@b.c", patron.Details.Email);
        Assert.Equal(["1", "2", "C", "S", "5", "M"], [patron.Details.AddressLine1, patron.Details.AddressLine2, patron.Details.City, patron.Details.State, patron.Details.Postcode, patron.Details.Country]);
        Assert.Equal("N", patron.Details.Note);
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
        Assert.Equal(expected, patron.Details.Ic);
    }

    [Fact]
    public void Behavior_06_checks_the_length_of_the_ic_after_it_is_normalized()
    {
        var thirtyTwo = string.Join("-", Enumerable.Repeat("ABCD", 8));

        Assert.True(NewPatron.TryCreate(PatronRequests.With(nameof(AddPatronRequest.Ic), SubmittedField.Of(thirtyTwo)), out var patron, out _));
        Assert.Equal(32, patron.Details.Ic.Length);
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
        nameof(AddPatronRequest.ChineseName) => patron.Details.ChineseName,
        nameof(AddPatronRequest.Email) => patron.Details.Email,
        nameof(AddPatronRequest.AddressLine1) => patron.Details.AddressLine1,
        nameof(AddPatronRequest.AddressLine2) => patron.Details.AddressLine2,
        nameof(AddPatronRequest.City) => patron.Details.City,
        nameof(AddPatronRequest.State) => patron.Details.State,
        nameof(AddPatronRequest.Postcode) => patron.Details.Postcode,
        nameof(AddPatronRequest.Country) => patron.Details.Country,
        nameof(AddPatronRequest.Note) => patron.Details.Note,
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, "Not an optional field."),
    };
}
