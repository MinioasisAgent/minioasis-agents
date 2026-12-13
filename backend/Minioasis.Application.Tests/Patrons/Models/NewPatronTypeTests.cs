using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Xunit;

namespace Minioasis.Application.Tests.Patrons.Models;

/// <summary>
/// The field rules of an added patron type (brief 004, part 3; behaviors 5, 6, and 7). A value that was missing,
/// <c>null</c>, or of the wrong JSON type reaches Application as <c>null</c>.
/// </summary>
public sealed class NewPatronTypeTests
{
    [Fact]
    public void Refuses_a_malformed_request_as_the_body_before_any_field()
    {
        Assert.False(NewPatronType.TryCreate(AddPatronTypeRequest.Malformed, out var patronType, out var invalidField));
        Assert.Null(patronType);
        Assert.Equal(PatronTypeField.Body, invalidField);
    }

    [Fact]
    public void Accepts_a_valid_request_with_each_value()
    {
        Assert.True(NewPatronType.TryCreate(Request(), out var patronType, out _));

        Assert.Equal("3-book patron", patronType.Name);
        Assert.Equal(30m, patronType.EnrolmentFee);
        Assert.Equal(12, patronType.MembershipMonths);
        Assert.Equal(3, patronType.Limits.BookLimit);
        Assert.Equal(21, patronType.Limits.LoanDays);
        Assert.Equal(2, patronType.Limits.Renewals);
        Assert.Equal(14, patronType.Limits.RenewalDays);
        Assert.Equal(0.5m, patronType.Limits.FinePerDay);
        Assert.Equal(5, patronType.Limits.ReservationsAllowed);
        Assert.Equal(3, patronType.Limits.PickupDays);
        Assert.Equal(50, patronType.Deposit);
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("99999", 99999)]
    [InlineData("50.0", 50)]
    public void Brief_030_accepts_a_deposit_that_is_a_whole_number_from_0_to_99999(string literal, int expected)
    {
        Assert.True(NewPatronType.TryCreate(Request(deposit: literal), out var patronType, out _));

        Assert.Equal(expected, patronType.Deposit);
    }

    [Theory]
    [InlineData("  3-book patron  ", "3-book patron")]
    [InlineData("\t3-book patron\n", "3-book patron")]
    [InlineData("\u00A03-book patron\u3000", "3-book patron")]
    [InlineData("a", "a")]
    [InlineData("  Gold  patron  ", "Gold  patron")]
    public void Removes_the_white_space_around_the_name_and_keeps_the_rest(string name, string expected)
    {
        Assert.True(NewPatronType.TryCreate(Request(name: name), out var patronType, out _));

        Assert.Equal(expected, patronType.Name);
    }

    [Fact]
    public void Accepts_a_name_of_50_characters_also_with_white_space_around_it()
    {
        var fifty = new string('a', 50);

        Assert.True(NewPatronType.TryCreate(Request(name: $"  {fifty}  "), out var patronType, out _));
        Assert.Equal(fifty, patronType.Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\u00A0\u3000")]
    public void Refuses_a_name_that_is_absent_or_empty_after_the_white_space_is_removed(string? name)
    {
        AssertInvalid(Request(name: name), PatronTypeField.Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Refuses_a_name_of_51_characters_also_with_white_space_around_it(string around)
    {
        AssertInvalid(Request(name: $"{around}{new string('a', 51)}{around}"), PatronTypeField.Name);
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
        Assert.True(NewPatronType.TryCreate(Request(bookLimit: literal), out var patronType, out _));

        Assert.Equal(expected, patronType.Limits.BookLimit);
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("12", 12)]
    [InlineData("12.0", 12)]
    [InlineData("1.2e1", 12)]
    public void Rule_028_7_accepts_a_membership_length_of_1_or_12_months(string literal, int expected)
    {
        Assert.True(NewPatronType.TryCreate(Request(membershipMonths: literal), out var patronType, out _));

        Assert.Equal(expected, patronType.MembershipMonths);
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("365", 365)]
    [InlineData("21.00", 21)]
    public void Accepts_loan_days_that_are_a_whole_number_from_1_to_365(string literal, int expected)
    {
        Assert.True(NewPatronType.TryCreate(Request(loanDays: literal), out var patronType, out _));

        Assert.Equal(expected, patronType.Limits.LoanDays);
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("-0", 0)]
    [InlineData("0e5", 0)]
    [InlineData("99", 99)]
    [InlineData("2e0", 2)]
    public void Accepts_renewals_that_are_a_whole_number_from_0_to_99(string literal, int expected)
    {
        Assert.True(NewPatronType.TryCreate(Request(renewals: literal), out var patronType, out _));

        Assert.Equal(expected, patronType.Limits.Renewals);
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("365", 365)]
    [InlineData("1.4e1", 14)]
    public void Accepts_renewal_days_that_are_a_whole_number_from_1_to_365(string literal, int expected)
    {
        Assert.True(NewPatronType.TryCreate(Request(renewalDays: literal), out var patronType, out _));

        Assert.Equal(expected, patronType.Limits.RenewalDays);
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
        Assert.True(NewPatronType.TryCreate(Request(enrolmentFee: literal), out var patronType, out _));

        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), patronType.EnrolmentFee);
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
        Assert.True(NewPatronType.TryCreate(Request(finePerDay: literal), out var patronType, out _));

        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), patronType.Limits.FinePerDay);
    }

    /// <summary>
    /// For each whole-number field: absent (missing, <c>null</c>, or of another JSON type, such as the string
    /// <c>"3"</c>), a fraction, one below the minimum, one above the maximum, and text that is not a JSON number.
    /// </summary>
    public static TheoryData<PatronTypeField, string?> InvalidWholeNumbers => new()
    {
        { PatronTypeField.BookLimit, null },
        { PatronTypeField.BookLimit, "1.5" },
        { PatronTypeField.BookLimit, "0" },
        { PatronTypeField.BookLimit, "100" },
        { PatronTypeField.BookLimit, "99.01" },
        { PatronTypeField.BookLimit, "1e2" },
        { PatronTypeField.BookLimit, "-1" },
        { PatronTypeField.MembershipMonths, null },
        { PatronTypeField.MembershipMonths, "1.5" },
        { PatronTypeField.MembershipMonths, "0" },
        { PatronTypeField.MembershipMonths, "121" },
        { PatronTypeField.MembershipMonths, "2" },
        { PatronTypeField.MembershipMonths, "6" },
        { PatronTypeField.MembershipMonths, "11" },
        { PatronTypeField.MembershipMonths, "13" },
        { PatronTypeField.MembershipMonths, "24" },
        { PatronTypeField.LoanDays, null },
        { PatronTypeField.LoanDays, "1.5" },
        { PatronTypeField.LoanDays, "0" },
        { PatronTypeField.LoanDays, "366" },
        { PatronTypeField.LoanDays, "3.00000000000000000000000000000001" },
        { PatronTypeField.Renewals, null },
        { PatronTypeField.Renewals, "1.5" },
        { PatronTypeField.Renewals, "-1" },
        { PatronTypeField.Renewals, "100" },
        { PatronTypeField.Renewals, "1e-1" },
        { PatronTypeField.RenewalDays, null },
        { PatronTypeField.RenewalDays, "1.5" },
        { PatronTypeField.RenewalDays, "0" },
        { PatronTypeField.RenewalDays, "366" },
        { PatronTypeField.RenewalDays, "1e99999999999" },
        { PatronTypeField.RenewalDays, "1e-99999999999" },
        { PatronTypeField.ReservationsAllowed, null },
        { PatronTypeField.ReservationsAllowed, "1.5" },
        { PatronTypeField.ReservationsAllowed, "-1" },
        { PatronTypeField.ReservationsAllowed, "100" },
        { PatronTypeField.PickupDays, null },
        { PatronTypeField.PickupDays, "1.5" },
        { PatronTypeField.PickupDays, "0" },
        { PatronTypeField.PickupDays, "100" },
        { PatronTypeField.Deposit, null },
        { PatronTypeField.Deposit, "0.5" },
        { PatronTypeField.Deposit, "-1" },
        { PatronTypeField.Deposit, "100000" },
    };

    [Theory]
    [MemberData(nameof(InvalidWholeNumbers))]
    public void Refuses_a_whole_number_field_that_is_absent_not_whole_or_out_of_range(PatronTypeField field, string? literal)
    {
        AssertInvalid(With(field, literal), field);
    }

    /// <summary>
    /// For each amount: absent, one cent below 0, a third decimal place that is not 0, and one cent above the maximum.
    /// </summary>
    public static TheoryData<PatronTypeField, string?> InvalidAmounts => new()
    {
        { PatronTypeField.EnrolmentFee, null },
        { PatronTypeField.EnrolmentFee, "-0.01" },
        { PatronTypeField.EnrolmentFee, "1.005" },
        { PatronTypeField.EnrolmentFee, "10000.00" },
        { PatronTypeField.EnrolmentFee, "1e4" },
        { PatronTypeField.EnrolmentFee, "1e-3" },
        { PatronTypeField.FinePerDay, null },
        { PatronTypeField.FinePerDay, "-0.01" },
        { PatronTypeField.FinePerDay, "1.005" },
        { PatronTypeField.FinePerDay, "1000.00" },
        { PatronTypeField.FinePerDay, "1e3" },
    };

    [Theory]
    [MemberData(nameof(InvalidAmounts))]
    public void Refuses_an_amount_that_is_absent_negative_has_a_third_decimal_place_or_is_too_large(
        PatronTypeField field,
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
        AssertInvalid(Request(bookLimit: literal), PatronTypeField.BookLimit);
        AssertInvalid(Request(finePerDay: literal), PatronTypeField.FinePerDay);
    }

    [Fact]
    public void Names_the_book_limit_when_the_book_limit_and_the_loan_days_are_both_0()
    {
        AssertInvalid(Request(bookLimit: "0", loanDays: "0"), PatronTypeField.BookLimit);
    }

    public static TheoryData<AddPatronTypeRequest, PatronTypeField> TwoInvalidFields => new()
    {
        { Request(name: "", finePerDay: "-1"), PatronTypeField.Name },
        { Request(bookLimit: "0", enrolmentFee: "-1"), PatronTypeField.BookLimit },
        { Request(enrolmentFee: "-1", membershipMonths: "0"), PatronTypeField.EnrolmentFee },
        { Request(enrolmentFee: "-1", loanDays: "0"), PatronTypeField.EnrolmentFee },
        { Request(membershipMonths: "0", loanDays: "0"), PatronTypeField.MembershipMonths },
        { Request(loanDays: "0", renewals: "-1"), PatronTypeField.LoanDays },
        { Request(renewals: "-1", renewalDays: "0"), PatronTypeField.Renewals },
        { Request(renewalDays: "0", finePerDay: "-1"), PatronTypeField.RenewalDays },
        { Request(finePerDay: "-1", reservationsAllowed: "-1"), PatronTypeField.FinePerDay },
        { Request(reservationsAllowed: "-1", pickupDays: "0"), PatronTypeField.ReservationsAllowed },
        { new AddPatronTypeRequest(null, null, null, null, null, null, null, null, null, null), PatronTypeField.Name },
        { Request(pickupDays: "0", deposit: "-1"), PatronTypeField.PickupDays },
    };

    [Theory]
    [MemberData(nameof(TwoInvalidFields))]
    public void Names_the_field_that_is_earlier_in_the_table_when_two_are_invalid(
        AddPatronTypeRequest request,
        PatronTypeField expected)
    {
        AssertInvalid(request, expected);
    }

    private static AddPatronTypeRequest With(PatronTypeField field, string? literal) => field switch
    {
        PatronTypeField.BookLimit => Request(bookLimit: literal),
        PatronTypeField.EnrolmentFee => Request(enrolmentFee: literal),
        PatronTypeField.MembershipMonths => Request(membershipMonths: literal),
        PatronTypeField.LoanDays => Request(loanDays: literal),
        PatronTypeField.Renewals => Request(renewals: literal),
        PatronTypeField.RenewalDays => Request(renewalDays: literal),
        PatronTypeField.FinePerDay => Request(finePerDay: literal),
        PatronTypeField.ReservationsAllowed => Request(reservationsAllowed: literal),
        PatronTypeField.PickupDays => Request(pickupDays: literal),
        PatronTypeField.Deposit => Request(deposit: literal),
        _ => throw new ArgumentOutOfRangeException(nameof(field), field, null),
    };

    /// <summary>A request whose values are valid unless the test names another.</summary>
    private static AddPatronTypeRequest Request(
        string? name = "3-book patron",
        string? bookLimit = "3",
        string? enrolmentFee = "30",
        string? membershipMonths = "12",
        string? loanDays = "21",
        string? renewals = "2",
        string? renewalDays = "14",
        string? finePerDay = "0.5",
        string? reservationsAllowed = "5",
        string? pickupDays = "3",
        string? deposit = "50") =>
        new(name, bookLimit, enrolmentFee, membershipMonths, loanDays, renewals, renewalDays, finePerDay, reservationsAllowed, pickupDays, deposit);

    private static void AssertInvalid(AddPatronTypeRequest request, PatronTypeField expected)
    {
        Assert.False(NewPatronType.TryCreate(request, out var patronType, out var invalidField));
        Assert.Null(patronType);
        Assert.Equal(expected, invalidField);
    }
}
