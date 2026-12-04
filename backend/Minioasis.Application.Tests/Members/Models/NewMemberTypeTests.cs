using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Requests;
using Xunit;

namespace Minioasis.Application.Tests.Members.Models;

/// <summary>
/// The field rules of an added member type (brief 004, part 3; behaviors 5, 6, and 7). A value that was missing,
/// <c>null</c>, or of the wrong JSON type reaches Application as <c>null</c>.
/// </summary>
public sealed class NewMemberTypeTests
{
    [Fact]
    public void Refuses_a_malformed_request_as_the_body_before_any_field()
    {
        Assert.False(NewMemberType.TryCreate(AddMemberTypeRequest.Malformed, out var memberType, out var invalidField));
        Assert.Null(memberType);
        Assert.Equal(MemberTypeField.Body, invalidField);
    }

    [Fact]
    public void Accepts_a_valid_request_with_each_value()
    {
        Assert.True(NewMemberType.TryCreate(Request(), out var memberType, out _));

        Assert.Equal("3-book member", memberType.Name);
        Assert.Equal(30m, memberType.EnrolmentFee);
        Assert.Equal(12, memberType.MembershipMonths);
        Assert.Equal(3, memberType.Limits.BookLimit);
        Assert.Equal(21, memberType.Limits.LoanDays);
        Assert.Equal(2, memberType.Limits.Renewals);
        Assert.Equal(14, memberType.Limits.RenewalDays);
        Assert.Equal(0.5m, memberType.Limits.FinePerDay);
    }

    [Theory]
    [InlineData("  3-book member  ", "3-book member")]
    [InlineData("\t3-book member\n", "3-book member")]
    [InlineData("\u00A03-book member\u3000", "3-book member")]
    [InlineData("a", "a")]
    [InlineData("  Gold  member  ", "Gold  member")]
    public void Removes_the_white_space_around_the_name_and_keeps_the_rest(string name, string expected)
    {
        Assert.True(NewMemberType.TryCreate(Request(name: name), out var memberType, out _));

        Assert.Equal(expected, memberType.Name);
    }

    [Fact]
    public void Accepts_a_name_of_50_characters_also_with_white_space_around_it()
    {
        var fifty = new string('a', 50);

        Assert.True(NewMemberType.TryCreate(Request(name: $"  {fifty}  "), out var memberType, out _));
        Assert.Equal(fifty, memberType.Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\u00A0\u3000")]
    public void Refuses_a_name_that_is_absent_or_empty_after_the_white_space_is_removed(string? name)
    {
        AssertInvalid(Request(name: name), MemberTypeField.Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Refuses_a_name_of_51_characters_also_with_white_space_around_it(string around)
    {
        AssertInvalid(Request(name: $"{around}{new string('a', 51)}{around}"), MemberTypeField.Name);
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("99", 99)]
    [InlineData("3.0", 3)]
    [InlineData("3e0", 3)]
    [InlineData("3E0", 3)]
    [InlineData("0.3e1", 3)]
    [InlineData("30e-1", 3)]
    [InlineData("3.000e+0", 3)]
    public void Accepts_a_book_limit_that_is_a_whole_number_from_1_to_99(string literal, int expected)
    {
        Assert.True(NewMemberType.TryCreate(Request(bookLimit: literal), out var memberType, out _));

        Assert.Equal(expected, memberType.Limits.BookLimit);
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("120", 120)]
    [InlineData("12.0", 12)]
    [InlineData("1.2e1", 12)]
    public void Accepts_a_membership_length_that_is_a_whole_number_from_1_to_120(string literal, int expected)
    {
        Assert.True(NewMemberType.TryCreate(Request(membershipMonths: literal), out var memberType, out _));

        Assert.Equal(expected, memberType.MembershipMonths);
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("365", 365)]
    [InlineData("21.00", 21)]
    public void Accepts_loan_days_that_are_a_whole_number_from_1_to_365(string literal, int expected)
    {
        Assert.True(NewMemberType.TryCreate(Request(loanDays: literal), out var memberType, out _));

        Assert.Equal(expected, memberType.Limits.LoanDays);
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("-0", 0)]
    [InlineData("0e5", 0)]
    [InlineData("99", 99)]
    [InlineData("2e0", 2)]
    public void Accepts_renewals_that_are_a_whole_number_from_0_to_99(string literal, int expected)
    {
        Assert.True(NewMemberType.TryCreate(Request(renewals: literal), out var memberType, out _));

        Assert.Equal(expected, memberType.Limits.Renewals);
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("365", 365)]
    [InlineData("1.4e1", 14)]
    public void Accepts_renewal_days_that_are_a_whole_number_from_1_to_365(string literal, int expected)
    {
        Assert.True(NewMemberType.TryCreate(Request(renewalDays: literal), out var memberType, out _));

        Assert.Equal(expected, memberType.Limits.RenewalDays);
    }

    [Theory]
    [InlineData("0", "0")]
    [InlineData("-0.00", "0")]
    [InlineData("10", "10")]
    [InlineData("10.5", "10.5")]
    [InlineData("10.50", "10.5")]
    [InlineData("10.500", "10.5")]
    [InlineData("1e2", "100")]
    [InlineData("1E-2", "0.01")]
    [InlineData("0.01", "0.01")]
    [InlineData("9999.99", "9999.99")]
    [InlineData("999999e-2", "9999.99")]
    public void Accepts_an_enrolment_fee_that_is_an_amount_from_0_to_9999_99(string literal, string expected)
    {
        Assert.True(NewMemberType.TryCreate(Request(enrolmentFee: literal), out var memberType, out _));

        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), memberType.EnrolmentFee);
    }

    [Theory]
    [InlineData("0", "0")]
    [InlineData("10", "10")]
    [InlineData("10.50", "10.5")]
    [InlineData("10.500", "10.5")]
    [InlineData("1e2", "100")]
    [InlineData("999.99", "999.99")]
    public void Accepts_a_fine_per_day_that_is_an_amount_from_0_to_999_99(string literal, string expected)
    {
        Assert.True(NewMemberType.TryCreate(Request(finePerDay: literal), out var memberType, out _));

        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), memberType.Limits.FinePerDay);
    }

    /// <summary>
    /// For each whole-number field: absent (missing, <c>null</c>, or of another JSON type, such as the string
    /// <c>"3"</c>), a fraction, one below the minimum, one above the maximum, and text that is not a JSON number.
    /// </summary>
    public static TheoryData<MemberTypeField, string?> InvalidWholeNumbers => new()
    {
        { MemberTypeField.BookLimit, null },
        { MemberTypeField.BookLimit, "1.5" },
        { MemberTypeField.BookLimit, "0" },
        { MemberTypeField.BookLimit, "100" },
        { MemberTypeField.BookLimit, "99.01" },
        { MemberTypeField.BookLimit, "1e2" },
        { MemberTypeField.BookLimit, "-1" },
        { MemberTypeField.MembershipMonths, null },
        { MemberTypeField.MembershipMonths, "1.5" },
        { MemberTypeField.MembershipMonths, "0" },
        { MemberTypeField.MembershipMonths, "121" },
        { MemberTypeField.LoanDays, null },
        { MemberTypeField.LoanDays, "1.5" },
        { MemberTypeField.LoanDays, "0" },
        { MemberTypeField.LoanDays, "366" },
        { MemberTypeField.LoanDays, "3.00000000000000000000000000000001" },
        { MemberTypeField.Renewals, null },
        { MemberTypeField.Renewals, "1.5" },
        { MemberTypeField.Renewals, "-1" },
        { MemberTypeField.Renewals, "100" },
        { MemberTypeField.Renewals, "1e-1" },
        { MemberTypeField.RenewalDays, null },
        { MemberTypeField.RenewalDays, "1.5" },
        { MemberTypeField.RenewalDays, "0" },
        { MemberTypeField.RenewalDays, "366" },
        { MemberTypeField.RenewalDays, "1e99999999999" },
        { MemberTypeField.RenewalDays, "1e-99999999999" },
    };

    [Theory]
    [MemberData(nameof(InvalidWholeNumbers))]
    public void Refuses_a_whole_number_field_that_is_absent_not_whole_or_out_of_range(MemberTypeField field, string? literal)
    {
        AssertInvalid(With(field, literal), field);
    }

    /// <summary>
    /// For each amount: absent, one cent below 0, a third decimal place that is not 0, and one cent above the maximum.
    /// </summary>
    public static TheoryData<MemberTypeField, string?> InvalidAmounts => new()
    {
        { MemberTypeField.EnrolmentFee, null },
        { MemberTypeField.EnrolmentFee, "-0.01" },
        { MemberTypeField.EnrolmentFee, "1.005" },
        { MemberTypeField.EnrolmentFee, "10000.00" },
        { MemberTypeField.EnrolmentFee, "1e4" },
        { MemberTypeField.EnrolmentFee, "1e-3" },
        { MemberTypeField.FinePerDay, null },
        { MemberTypeField.FinePerDay, "-0.01" },
        { MemberTypeField.FinePerDay, "1.005" },
        { MemberTypeField.FinePerDay, "1000.00" },
        { MemberTypeField.FinePerDay, "1e3" },
    };

    [Theory]
    [MemberData(nameof(InvalidAmounts))]
    public void Refuses_an_amount_that_is_absent_negative_has_a_third_decimal_place_or_is_too_large(
        MemberTypeField field,
        string? literal)
    {
        AssertInvalid(With(field, literal), field);
    }

    /// <summary>Text that is not a JSON number, which Api never passes, is refused all the same.</summary>
    [Theory]
    [InlineData("")]
    [InlineData(" 3")]
    [InlineData("3 ")]
    [InlineData("+3")]
    [InlineData("03")]
    [InlineData("3.")]
    [InlineData(".5")]
    [InlineData("3e")]
    [InlineData("3e+")]
    [InlineData("1,5")]
    [InlineData("abc")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("0x10")]
    [InlineData("３")]
    public void Refuses_text_that_is_not_a_json_number(string literal)
    {
        AssertInvalid(Request(bookLimit: literal), MemberTypeField.BookLimit);
        AssertInvalid(Request(finePerDay: literal), MemberTypeField.FinePerDay);
    }

    [Fact]
    public void Names_the_book_limit_when_the_book_limit_and_the_loan_days_are_both_0()
    {
        AssertInvalid(Request(bookLimit: "0", loanDays: "0"), MemberTypeField.BookLimit);
    }

    public static TheoryData<AddMemberTypeRequest, MemberTypeField> TwoInvalidFields => new()
    {
        { Request(name: "", finePerDay: "-1"), MemberTypeField.Name },
        { Request(bookLimit: "0", enrolmentFee: "-1"), MemberTypeField.BookLimit },
        { Request(enrolmentFee: "-1", membershipMonths: "0"), MemberTypeField.EnrolmentFee },
        { Request(enrolmentFee: "-1", loanDays: "0"), MemberTypeField.EnrolmentFee },
        { Request(membershipMonths: "0", loanDays: "0"), MemberTypeField.MembershipMonths },
        { Request(loanDays: "0", renewals: "-1"), MemberTypeField.LoanDays },
        { Request(renewals: "-1", renewalDays: "0"), MemberTypeField.Renewals },
        { Request(renewalDays: "0", finePerDay: "-1"), MemberTypeField.RenewalDays },
        { new AddMemberTypeRequest(null, null, null, null, null, null, null, null), MemberTypeField.Name },
    };

    [Theory]
    [MemberData(nameof(TwoInvalidFields))]
    public void Names_the_field_that_is_earlier_in_the_table_when_two_are_invalid(
        AddMemberTypeRequest request,
        MemberTypeField expected)
    {
        AssertInvalid(request, expected);
    }

    private static AddMemberTypeRequest With(MemberTypeField field, string? literal) => field switch
    {
        MemberTypeField.BookLimit => Request(bookLimit: literal),
        MemberTypeField.EnrolmentFee => Request(enrolmentFee: literal),
        MemberTypeField.MembershipMonths => Request(membershipMonths: literal),
        MemberTypeField.LoanDays => Request(loanDays: literal),
        MemberTypeField.Renewals => Request(renewals: literal),
        MemberTypeField.RenewalDays => Request(renewalDays: literal),
        MemberTypeField.FinePerDay => Request(finePerDay: literal),
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
    };

    /// <summary>A request whose values are valid unless the test names another.</summary>
    private static AddMemberTypeRequest Request(
        string? name = "3-book member",
        string? bookLimit = "3",
        string? enrolmentFee = "30",
        string? membershipMonths = "12",
        string? loanDays = "21",
        string? renewals = "2",
        string? renewalDays = "14",
        string? finePerDay = "0.5") =>
        new(name, bookLimit, enrolmentFee, membershipMonths, loanDays, renewals, renewalDays, finePerDay);

    private static void AssertInvalid(AddMemberTypeRequest request, MemberTypeField expected)
    {
        Assert.False(NewMemberType.TryCreate(request, out var memberType, out var invalidField));
        Assert.Null(memberType);
        Assert.Equal(expected, invalidField);
    }
}
