using Minioasis.Application.Members.Errors;
using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Requests;
using Minioasis.Application.Shared.Requests;
using Minioasis.Application.Tests.Members.TestDoubles;
using Xunit;

namespace Minioasis.Application.Tests.Members.Models;

/// <summary>
/// The rules of brief 003, part 3, for the fields of an add request: behaviors 4, 5, and 6. "A number" is a field of
/// the wrong JSON type, which Api reports as <see cref="SubmittedField.WrongType"/>.
/// </summary>
public sealed class NewMemberTests
{
    private const string Absent = "absent";
    private const string Wrong = "wrong type";
    private const string Text = "text";

    private static readonly Dictionary<string, string> CodeOf = new()
    {
        [nameof(AddMemberRequest.FirstName)] = "members.invalid_first_name",
        [nameof(AddMemberRequest.LastName)] = "members.invalid_last_name",
        [nameof(AddMemberRequest.ChineseName)] = "members.invalid_chinese_name",
        [nameof(AddMemberRequest.DateEnrolled)] = "members.invalid_date_enrolled",
        [nameof(AddMemberRequest.ExpiryDate)] = "members.invalid_expiry_date",
        [nameof(AddMemberRequest.MemberTypeId)] = "members.invalid_member_type",
        [nameof(AddMemberRequest.GroupId)] = "members.invalid_group",
        [nameof(AddMemberRequest.Gender)] = "members.invalid_gender",
        [nameof(AddMemberRequest.Ic)] = "members.invalid_ic",
        [nameof(AddMemberRequest.Mobile)] = "members.invalid_mobile",
        [nameof(AddMemberRequest.Email)] = "members.invalid_email",
        [nameof(AddMemberRequest.AddressLine1)] = "members.invalid_address",
        [nameof(AddMemberRequest.AddressLine2)] = "members.invalid_address",
        [nameof(AddMemberRequest.City)] = "members.invalid_address",
        [nameof(AddMemberRequest.State)] = "members.invalid_address",
        [nameof(AddMemberRequest.Postcode)] = "members.invalid_address",
        [nameof(AddMemberRequest.Country)] = "members.invalid_address",
        [nameof(AddMemberRequest.Note)] = "members.invalid_note",
    };

    private static readonly Dictionary<string, int> RequiredTextMaximum = new()
    {
        [nameof(AddMemberRequest.FirstName)] = 255,
        [nameof(AddMemberRequest.LastName)] = 255,
        [nameof(AddMemberRequest.MemberTypeId)] = 10,
        [nameof(AddMemberRequest.GroupId)] = 80,
        [nameof(AddMemberRequest.Ic)] = 32,
        [nameof(AddMemberRequest.Mobile)] = 32,
    };

    private static readonly Dictionary<string, int> OptionalTextMaximum = new()
    {
        [nameof(AddMemberRequest.ChineseName)] = 255,
        [nameof(AddMemberRequest.Email)] = 254,
        [nameof(AddMemberRequest.AddressLine1)] = 255,
        [nameof(AddMemberRequest.AddressLine2)] = 255,
        [nameof(AddMemberRequest.City)] = 255,
        [nameof(AddMemberRequest.State)] = 255,
        [nameof(AddMemberRequest.Postcode)] = 32,
        [nameof(AddMemberRequest.Country)] = 255,
        [nameof(AddMemberRequest.Note)] = 1000,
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

        foreach (var field in new[] { nameof(AddMemberRequest.DateEnrolled), nameof(AddMemberRequest.ExpiryDate), nameof(AddMemberRequest.Gender) })
        {
            data.Add(field, Absent, null);
            data.Add(field, Wrong, null);
            data.Add(field, Text, "");
            data.Add(field, Text, "   ");
        }

        foreach (var field in new[] { nameof(AddMemberRequest.DateEnrolled), nameof(AddMemberRequest.ExpiryDate) })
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

        data.Add(nameof(AddMemberRequest.ExpiryDate), Text, "2026-12-04");
        data.Add(nameof(AddMemberRequest.ExpiryDate), Text, "2026-12-03");
        data.Add(nameof(AddMemberRequest.Gender), Text, "M");
        data.Add(nameof(AddMemberRequest.Gender), Text, "other");
        data.Add(nameof(AddMemberRequest.Gender), Text, "Male");
        data.Add(nameof(AddMemberRequest.Gender), Text, " male ");
        data.Add(nameof(AddMemberRequest.Ic), Text, "900101-01-123!");
        data.Add(nameof(AddMemberRequest.Ic), Text, new string('a', 33));
        data.Add(nameof(AddMemberRequest.Ic), Text, "9001 01-1234");
        data.Add(nameof(AddMemberRequest.Ic), Text, "900101_01_1234");
        data.Add(nameof(AddMemberRequest.Ic), Text, "9001ı01");
        data.Add(nameof(AddMemberRequest.Ic), Text, "- -");
        data.Add(nameof(AddMemberRequest.Email), Text, "a");
        data.Add(nameof(AddMemberRequest.Email), Text, "@a");
        data.Add(nameof(AddMemberRequest.Email), Text, "a@");
        data.Add(nameof(AddMemberRequest.Email), Text, "a@b@c");
        data.Add(nameof(AddMemberRequest.Email), Text, "a b@c");
        data.Add(nameof(AddMemberRequest.Email), Text, "a b@c");
        data.Add(nameof(AddMemberRequest.Note), Text, "5 > 3");
        data.Add(nameof(AddMemberRequest.Note), Text, "a<b");
        return data;
    }

    [Theory]
    [MemberData(nameof(InvalidFields))]
    public void Behavior_04_refuses_each_invalid_field_with_the_code_of_its_row(string field, string kind, string? text)
    {
        var request = MemberRequests.With(field, Field(kind, text));

        Assert.False(NewMember.TryCreate(request, out var member, out var error));
        Assert.Null(member);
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
        var request = MemberRequests.With(field, Field(kind, text));

        Assert.True(NewMember.TryCreate(request, out var member, out _));
        Assert.Null(OptionalValue(member, field));
    }

    public static TheoryData<string> OptionalFields => [.. OptionalTextMaximum.Keys];

    [Theory]
    [MemberData(nameof(OptionalFields))]
    public void Behavior_04_accepts_an_optional_field_of_its_maximum_length(string field)
    {
        var value = LongValue(field, OptionalTextMaximum[field]);

        Assert.True(NewMember.TryCreate(MemberRequests.With(field, SubmittedField.Of(value)), out var member, out _));
        Assert.Equal(value, OptionalValue(member, field));
    }

    public static TheoryData<string> RequiredTextFields => [.. RequiredTextMaximum.Keys];

    [Theory]
    [MemberData(nameof(RequiredTextFields))]
    public void Behavior_04_accepts_a_required_text_field_of_1_character_and_of_its_maximum_length(string field)
    {
        Assert.True(NewMember.TryCreate(MemberRequests.With(field, SubmittedField.Of("A")), out _, out _));
        Assert.True(NewMember.TryCreate(
            MemberRequests.With(field, SubmittedField.Of(new string('A', RequiredTextMaximum[field]))),
            out _,
            out _));
    }

    [Fact]
    public void Behavior_04_counts_a_character_as_one_utf16_code_unit()
    {
        var surrogatePairs = string.Concat(Enumerable.Repeat("😀", 128));

        Assert.Equal(256, surrogatePairs.Length);
        Assert.False(NewMember.TryCreate(
            MemberRequests.With(nameof(AddMemberRequest.FirstName), SubmittedField.Of(surrogatePairs)),
            out _,
            out var error));
        Assert.Same(MemberErrorDefinitions.InvalidFirstName, error);
    }

    [Fact]
    public void Behavior_04_refuses_a_malformed_body_as_an_invalid_request()
    {
        Assert.False(NewMember.TryCreate(AddMemberRequest.Malformed, out _, out var error));
        Assert.Same(MemberErrorDefinitions.InvalidRequest, error);
    }

    [Fact]
    public void Behavior_02_accepts_a_request_without_the_optional_fields()
    {
        Assert.True(NewMember.TryCreate(MemberRequests.RequiredOnly(), out var member, out _));

        Assert.All(OptionalTextMaximum.Keys, field => Assert.Null(OptionalValue(member, field)));
    }

    [Fact]
    public void Behavior_01_holds_every_field_of_a_valid_request()
    {
        Assert.True(NewMember.TryCreate(MemberRequests.Valid(), out var member, out _));

        Assert.Equal("Mei Ling", member.FirstName);
        Assert.Equal("Tan", member.LastName);
        Assert.Equal("陈美玲", member.ChineseName);
        Assert.Equal(new DateOnly(2026, 12, 4), member.DateEnrolled);
        Assert.Equal(new DateOnly(2027, 12, 4), member.ExpiryDate);
        Assert.Equal("M3", member.MemberTypeId);
        Assert.Equal("FAMILY", member.GroupId);
        Assert.Equal(MemberGender.Female, member.Gender);
        Assert.Equal("900101011234", member.Ic);
        Assert.Equal("012-345 6789", member.Mobile);
        Assert.Equal("meiling@example.com", member.Email);
        Assert.Equal("12 Jalan Example", member.AddressLine1);
        Assert.Equal("Taman Example", member.AddressLine2);
        Assert.Equal("Kuala Lumpur", member.City);
        Assert.Equal("Wilayah Persekutuan", member.State);
        Assert.Equal("50000", member.Postcode);
        Assert.Equal("Malaysia", member.Country);
        Assert.Equal("Prefers a phone call.", member.Note);
    }

    [Theory]
    [InlineData("male", MemberGender.Male)]
    [InlineData("female", MemberGender.Female)]
    public void Behavior_04_accepts_the_gender_male_or_female(string text, MemberGender expected)
    {
        Assert.True(NewMember.TryCreate(MemberRequests.With(nameof(AddMemberRequest.Gender), SubmittedField.Of(text)), out var member, out _));
        Assert.Equal(expected, member.Gender);
    }

    [Theory]
    [InlineData("2024-02-29", "2024-03-01")]
    [InlineData("2026-12-31", "2027-01-01")]
    [InlineData("0001-01-01", "9999-12-31")]
    public void Behavior_04_accepts_calendar_dates_with_the_expiry_date_later(string enrolled, string expiry)
    {
        var request = MemberRequests.Valid() with
        {
            DateEnrolled = SubmittedField.Of(enrolled),
            ExpiryDate = SubmittedField.Of(expiry),
        };

        Assert.True(NewMember.TryCreate(request, out var member, out _));
        Assert.Equal(DateOnly.ParseExact(enrolled, "yyyy-MM-dd"), member.DateEnrolled);
        Assert.Equal(DateOnly.ParseExact(expiry, "yyyy-MM-dd"), member.ExpiryDate);
    }

    [Theory]
    [InlineData("a@b")]
    [InlineData("first.last+tag@example.co.uk")]
    public void Behavior_04_accepts_an_email_with_one_at_sign_inside(string email)
    {
        Assert.True(NewMember.TryCreate(MemberRequests.With(nameof(AddMemberRequest.Email), SubmittedField.Of(email)), out var member, out _));
        Assert.Equal(email, member.Email);
    }

    [Fact]
    public void Behavior_04_accepts_a_note_with_other_special_characters()
    {
        const string note = "R&D, 50% \"off\"; call 5-6pm\nsecond line";

        Assert.True(NewMember.TryCreate(MemberRequests.With(nameof(AddMemberRequest.Note), SubmittedField.Of(note)), out var member, out _));
        Assert.Equal(note, member.Note);
    }

    [Fact]
    public void Behavior_05_names_the_field_that_is_earlier_in_the_table_when_two_are_invalid()
    {
        var request = MemberRequests.Valid() with
        {
            Note = SubmittedField.Of("<b>"),
            Gender = SubmittedField.Of("x"),
            Mobile = SubmittedField.Absent,
        };

        Assert.False(NewMember.TryCreate(request, out _, out var error));
        Assert.Same(MemberErrorDefinitions.InvalidGender, error);
    }

    public static TheoryData<string, string> EarlierAndLaterFields()
    {
        var order = new[]
        {
            nameof(AddMemberRequest.FirstName), nameof(AddMemberRequest.LastName), nameof(AddMemberRequest.ChineseName),
            nameof(AddMemberRequest.DateEnrolled), nameof(AddMemberRequest.ExpiryDate), nameof(AddMemberRequest.MemberTypeId),
            nameof(AddMemberRequest.GroupId), nameof(AddMemberRequest.Gender), nameof(AddMemberRequest.Ic),
            nameof(AddMemberRequest.Mobile), nameof(AddMemberRequest.Email), nameof(AddMemberRequest.AddressLine1),
            nameof(AddMemberRequest.Note),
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
        var request = MemberRequests.With(MemberRequests.With(earlier, SubmittedField.WrongType), later, SubmittedField.WrongType);

        Assert.False(NewMember.TryCreate(request, out _, out var error));
        Assert.Equal(CodeOf[earlier], error.Code);
    }

    [Fact]
    public void Behavior_05_checks_the_body_before_every_field()
    {
        var request = AddMemberRequest.Malformed with
        {
            FirstName = SubmittedField.WrongType
        };

        Assert.False(NewMember.TryCreate(request, out _, out var error));
        Assert.Same(MemberErrorDefinitions.InvalidRequest, error);
    }

    [Fact]
    public void Behavior_06_removes_the_white_space_around_each_text_field()
    {
        var request = MemberRequests.Valid() with
        {
            FirstName = SubmittedField.Of("  Mei Ling  "),
            LastName = SubmittedField.Of("\tTan\n"),
            ChineseName = SubmittedField.Of("　陈美玲　"),
            MemberTypeId = SubmittedField.Of(" M3 "),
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

        Assert.True(NewMember.TryCreate(request, out var member, out _));

        Assert.Equal("Mei Ling", member.FirstName);
        Assert.Equal("Tan", member.LastName);
        Assert.Equal("陈美玲", member.ChineseName);
        Assert.Equal("M3", member.MemberTypeId);
        Assert.Equal("FAMILY", member.GroupId);
        Assert.Equal("012", member.Mobile);
        Assert.Equal("a@b.c", member.Email);
        Assert.Equal(["1", "2", "C", "S", "5", "M"], [member.AddressLine1, member.AddressLine2, member.City, member.State, member.Postcode, member.Country]);
        Assert.Equal("N", member.Note);
    }

    [Fact]
    public void Behavior_06_checks_the_length_after_the_white_space_is_removed()
    {
        var request = MemberRequests.With(nameof(AddMemberRequest.MemberTypeId), SubmittedField.Of("  " + new string('A', 10) + "  "));

        Assert.True(NewMember.TryCreate(request, out var member, out _));
        Assert.Equal(new string('A', 10), member.MemberTypeId);
    }

    [Theory]
    [InlineData("900101-01-1234", "900101011234")]
    [InlineData("s 1234567 a", "S1234567A")]
    [InlineData("  a1-b2  ", "A1B2")]
    [InlineData("--x--", "X")]
    public void Behavior_06_normalizes_the_ic(string text, string expected)
    {
        Assert.True(NewMember.TryCreate(MemberRequests.With(nameof(AddMemberRequest.Ic), SubmittedField.Of(text)), out var member, out _));
        Assert.Equal(expected, member.Ic);
    }

    [Fact]
    public void Behavior_06_checks_the_length_of_the_ic_after_it_is_normalized()
    {
        var thirtyTwo = string.Join("-", Enumerable.Repeat("ABCD", 8));

        Assert.True(NewMember.TryCreate(MemberRequests.With(nameof(AddMemberRequest.Ic), SubmittedField.Of(thirtyTwo)), out var member, out _));
        Assert.Equal(32, member.Ic.Length);
    }

    private static SubmittedField Field(string kind, string? text) => kind switch
    {
        Absent => SubmittedField.Absent,
        Wrong => SubmittedField.WrongType,
        _ => SubmittedField.Of(text!),
    };

    /// <summary>A valid value of the given length: for the email, one with an @ inside.</summary>
    private static string LongValue(string field, int length) =>
        field == nameof(AddMemberRequest.Email)
            ? "a@" + new string('b', length - 2)
            : new string('x', length);

    private static string? OptionalValue(NewMember member, string field) => field switch
    {
        nameof(AddMemberRequest.ChineseName) => member.ChineseName,
        nameof(AddMemberRequest.Email) => member.Email,
        nameof(AddMemberRequest.AddressLine1) => member.AddressLine1,
        nameof(AddMemberRequest.AddressLine2) => member.AddressLine2,
        nameof(AddMemberRequest.City) => member.City,
        nameof(AddMemberRequest.State) => member.State,
        nameof(AddMemberRequest.Postcode) => member.Postcode,
        nameof(AddMemberRequest.Country) => member.Country,
        nameof(AddMemberRequest.Note) => member.Note,
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, "Not an optional field."),
    };
}
