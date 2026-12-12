using Minioasis.Application.Patrons.Models;
using Minioasis.Application.Patrons.Requests;
using Xunit;

namespace Minioasis.Application.Tests.Patrons.Models;

/// <summary>
/// The field rules of the five limits, as a change of the limits checks them (brief 004, part 3; behavior 13).
/// </summary>
public sealed class PatronTypeLimitsTests
{
    private static readonly string?[] Valid = ["3", "21", "2", "14", "0.5", "5", "3"];

    [Fact]
    public void Refuses_a_malformed_request_as_the_body_before_any_limit()
    {
        Assert.False(PatronTypeLimits.TryCreate(SetPatronTypeLimitsRequest.Malformed("GOLD"), out var limits, out var invalidField));
        Assert.Null(limits);
        Assert.Equal(PatronTypeField.Body, invalidField);
    }

    [Fact]
    public void Reads_the_seven_limits_of_a_request_to_set_them()
    {
        Assert.True(PatronTypeLimits.TryCreate(
            new SetPatronTypeLimitsRequest("GOLD", "3", "21", "2", "14", "0.5", "5", "3"),
            out var limits,
            out _));
        Assert.Equal((3, 21, 2, 14, 0.5m), (limits.BookLimit, limits.LoanDays, limits.Renewals, limits.RenewalDays, limits.FinePerDay));
        Assert.Equal((5, 3), (limits.ReservationsAllowed, limits.PickupDays));
    }

    [Fact]
    public void Names_the_first_invalid_limit_of_a_request_to_set_them()
    {
        Assert.False(PatronTypeLimits.TryCreate(
            new SetPatronTypeLimitsRequest("GOLD", "0", "0", "2", "14", "0.5", "5", "3"),
            out _,
            out var invalidField));
        Assert.Equal(PatronTypeField.BookLimit, invalidField);
    }

    [Fact]
    public void Accepts_seven_valid_limits()
    {
        Assert.True(TryCreate(Valid, out var limits, out _));

        Assert.Equal(3, limits.BookLimit);
        Assert.Equal(21, limits.LoanDays);
        Assert.Equal(2, limits.Renewals);
        Assert.Equal(14, limits.RenewalDays);
        Assert.Equal(0.5m, limits.FinePerDay);
        Assert.Equal(5, limits.ReservationsAllowed);
        Assert.Equal(3, limits.PickupDays);
    }

    [Fact]
    public void Accepts_the_lowest_and_the_highest_value_of_each_limit()
    {
        Assert.True(TryCreate(["1", "1", "0", "1", "0", "0", "1"], out var lowest, out _));
        Assert.True(TryCreate(["99", "365", "99", "365", "999.99", "99", "99"], out var highest, out _));

        Assert.Equal((1, 1, 0, 1, 0m), (lowest.BookLimit, lowest.LoanDays, lowest.Renewals, lowest.RenewalDays, lowest.FinePerDay));
        Assert.Equal(
            (99, 365, 99, 365, 999.99m),
            (highest.BookLimit, highest.LoanDays, highest.Renewals, highest.RenewalDays, highest.FinePerDay));
        Assert.Equal((0, 1, 99, 99), (lowest.ReservationsAllowed, lowest.PickupDays, highest.ReservationsAllowed, highest.PickupDays));
    }

    [Fact]
    public void Accepts_whole_numbers_and_amounts_by_their_exact_value_however_they_are_written()
    {
        Assert.True(TryCreate(["3.0", "3e0", "2.00", "1.4E1", "10.500", "5.0", "3e0"], out var limits, out _));

        Assert.Equal((3, 3, 2, 14, 10.5m), (limits.BookLimit, limits.LoanDays, limits.Renewals, limits.RenewalDays, limits.FinePerDay));
    }

    public static TheoryData<int, string?, PatronTypeField> InvalidLimits => new()
    {
        { 0, null, PatronTypeField.BookLimit },
        { 0, "1.5", PatronTypeField.BookLimit },
        { 0, "0", PatronTypeField.BookLimit },
        { 0, "100", PatronTypeField.BookLimit },
        { 1, null, PatronTypeField.LoanDays },
        { 1, "1.5", PatronTypeField.LoanDays },
        { 1, "0", PatronTypeField.LoanDays },
        { 1, "366", PatronTypeField.LoanDays },
        { 2, null, PatronTypeField.Renewals },
        { 2, "1.5", PatronTypeField.Renewals },
        { 2, "-1", PatronTypeField.Renewals },
        { 2, "100", PatronTypeField.Renewals },
        { 3, null, PatronTypeField.RenewalDays },
        { 3, "1.5", PatronTypeField.RenewalDays },
        { 3, "0", PatronTypeField.RenewalDays },
        { 3, "366", PatronTypeField.RenewalDays },
        { 4, null, PatronTypeField.FinePerDay },
        { 4, "-0.01", PatronTypeField.FinePerDay },
        { 4, "1.005", PatronTypeField.FinePerDay },
        { 4, "1000.00", PatronTypeField.FinePerDay },
        { 5, null, PatronTypeField.ReservationsAllowed },
        { 5, "1.5", PatronTypeField.ReservationsAllowed },
        { 5, "-1", PatronTypeField.ReservationsAllowed },
        { 5, "100", PatronTypeField.ReservationsAllowed },
        { 6, null, PatronTypeField.PickupDays },
        { 6, "1.5", PatronTypeField.PickupDays },
        { 6, "0", PatronTypeField.PickupDays },
        { 6, "100", PatronTypeField.PickupDays },
    };

    [Theory]
    [MemberData(nameof(InvalidLimits))]
    public void Refuses_each_limit_that_is_absent_not_whole_or_out_of_range(int index, string? literal, PatronTypeField expected)
    {
        var values = (string?[])Valid.Clone();
        values[index] = literal;

        AssertInvalid(values, expected);
    }

    [Theory]
    [InlineData(new[] { "0", "0", "2", "14", "0.5", "5", "3" }, PatronTypeField.BookLimit)]
    [InlineData(new[] { "3", "0", "-1", "14", "0.5", "5", "3" }, PatronTypeField.LoanDays)]
    [InlineData(new[] { "3", "21", "-1", "0", "0.5", "5", "3" }, PatronTypeField.Renewals)]
    [InlineData(new[] { "3", "21", "2", "0", "-1", "5", "3" }, PatronTypeField.RenewalDays)]
    [InlineData(new[] { "3", "21", "2", "14", "-1", "-1", "3" }, PatronTypeField.FinePerDay)]
    [InlineData(new[] { "3", "21", "2", "14", "0.5", "100", "0" }, PatronTypeField.ReservationsAllowed)]
    [InlineData(new string?[] { null, null, null, null, null, null, null }, PatronTypeField.BookLimit)]
    public void Names_the_limit_that_is_earliest_in_the_table_when_several_are_invalid(string?[] values, PatronTypeField expected)
    {
        AssertInvalid(values, expected);
    }

    private static void AssertInvalid(string?[] values, PatronTypeField expected)
    {
        Assert.False(TryCreate(values, out var limits, out var invalidField));
        Assert.Null(limits);
        Assert.Equal(expected, invalidField);
    }

    private static bool TryCreate(string?[] values, out PatronTypeLimits limits, out PatronTypeField invalidField)
    {
        var created = PatronTypeLimits.TryCreate(values[0], values[1], values[2], values[3], values[4], values[5], values[6], out var result, out invalidField);
        limits = result!;
        return created;
    }
}
