using Minioasis.Application.Members.Models;
using Minioasis.Application.Members.Requests;
using Xunit;

namespace Minioasis.Application.Tests.Members.Models;

/// <summary>
/// The field rules of the five limits, as a change of the limits checks them (brief 004, part 3; behavior 13).
/// </summary>
public sealed class MemberTypeLimitsTests
{
    private static readonly string?[] Valid = ["3", "21", "2", "14", "0.5"];

    [Fact]
    public void Refuses_a_malformed_request_as_the_body_before_any_limit()
    {
        Assert.False(MemberTypeLimits.TryCreate(SetMemberTypeLimitsRequest.Malformed("GOLD"), out var limits, out var invalidField));
        Assert.Null(limits);
        Assert.Equal(MemberTypeField.Body, invalidField);
    }

    [Fact]
    public void Reads_the_five_limits_of_a_request_to_set_them()
    {
        Assert.True(MemberTypeLimits.TryCreate(
            new SetMemberTypeLimitsRequest("GOLD", "3", "21", "2", "14", "0.5"),
            out var limits,
            out _));
        Assert.Equal((3, 21, 2, 14, 0.5m), (limits.BookLimit, limits.LoanDays, limits.Renewals, limits.RenewalDays, limits.FinePerDay));
    }

    [Fact]
    public void Names_the_first_invalid_limit_of_a_request_to_set_them()
    {
        Assert.False(MemberTypeLimits.TryCreate(
            new SetMemberTypeLimitsRequest("GOLD", "0", "0", "2", "14", "0.5"),
            out _,
            out var invalidField));
        Assert.Equal(MemberTypeField.BookLimit, invalidField);
    }

    [Fact]
    public void Accepts_five_valid_limits()
    {
        Assert.True(TryCreate(Valid, out var limits, out _));

        Assert.Equal(3, limits.BookLimit);
        Assert.Equal(21, limits.LoanDays);
        Assert.Equal(2, limits.Renewals);
        Assert.Equal(14, limits.RenewalDays);
        Assert.Equal(0.5m, limits.FinePerDay);
    }

    [Fact]
    public void Accepts_the_lowest_and_the_highest_value_of_each_limit()
    {
        Assert.True(TryCreate(["1", "1", "0", "1", "0"], out var lowest, out _));
        Assert.True(TryCreate(["99", "365", "99", "365", "999.99"], out var highest, out _));

        Assert.Equal((1, 1, 0, 1, 0m), (lowest.BookLimit, lowest.LoanDays, lowest.Renewals, lowest.RenewalDays, lowest.FinePerDay));
        Assert.Equal(
            (99, 365, 99, 365, 999.99m),
            (highest.BookLimit, highest.LoanDays, highest.Renewals, highest.RenewalDays, highest.FinePerDay));
    }

    [Fact]
    public void Accepts_whole_numbers_and_amounts_by_their_exact_value_however_they_are_written()
    {
        Assert.True(TryCreate(["3.0", "3e0", "2.00", "1.4E1", "10.500"], out var limits, out _));

        Assert.Equal((3, 3, 2, 14, 10.5m), (limits.BookLimit, limits.LoanDays, limits.Renewals, limits.RenewalDays, limits.FinePerDay));
    }

    public static TheoryData<int, string?, MemberTypeField> InvalidLimits => new()
    {
        { 0, null, MemberTypeField.BookLimit },
        { 0, "1.5", MemberTypeField.BookLimit },
        { 0, "0", MemberTypeField.BookLimit },
        { 0, "100", MemberTypeField.BookLimit },
        { 1, null, MemberTypeField.LoanDays },
        { 1, "1.5", MemberTypeField.LoanDays },
        { 1, "0", MemberTypeField.LoanDays },
        { 1, "366", MemberTypeField.LoanDays },
        { 2, null, MemberTypeField.Renewals },
        { 2, "1.5", MemberTypeField.Renewals },
        { 2, "-1", MemberTypeField.Renewals },
        { 2, "100", MemberTypeField.Renewals },
        { 3, null, MemberTypeField.RenewalDays },
        { 3, "1.5", MemberTypeField.RenewalDays },
        { 3, "0", MemberTypeField.RenewalDays },
        { 3, "366", MemberTypeField.RenewalDays },
        { 4, null, MemberTypeField.FinePerDay },
        { 4, "-0.01", MemberTypeField.FinePerDay },
        { 4, "1.005", MemberTypeField.FinePerDay },
        { 4, "1000.00", MemberTypeField.FinePerDay },
    };

    [Theory]
    [MemberData(nameof(InvalidLimits))]
    public void Refuses_each_limit_that_is_absent_not_whole_or_out_of_range(int index, string? literal, MemberTypeField expected)
    {
        var values = (string?[])Valid.Clone();
        values[index] = literal;

        AssertInvalid(values, expected);
    }

    [Theory]
    [InlineData(new[] { "0", "0", "2", "14", "0.5" }, MemberTypeField.BookLimit)]
    [InlineData(new[] { "3", "0", "-1", "14", "0.5" }, MemberTypeField.LoanDays)]
    [InlineData(new[] { "3", "21", "-1", "0", "0.5" }, MemberTypeField.Renewals)]
    [InlineData(new[] { "3", "21", "2", "0", "-1" }, MemberTypeField.RenewalDays)]
    [InlineData(new string?[] { null, null, null, null, null }, MemberTypeField.BookLimit)]
    public void Names_the_limit_that_is_earliest_in_the_table_when_several_are_invalid(string?[] values, MemberTypeField expected)
    {
        AssertInvalid(values, expected);
    }

    private static void AssertInvalid(string?[] values, MemberTypeField expected)
    {
        Assert.False(TryCreate(values, out var limits, out var invalidField));
        Assert.Null(limits);
        Assert.Equal(expected, invalidField);
    }

    private static bool TryCreate(string?[] values, out MemberTypeLimits limits, out MemberTypeField invalidField)
    {
        var created = MemberTypeLimits.TryCreate(values[0], values[1], values[2], values[3], values[4], out var result, out invalidField);
        limits = result!;
        return created;
    }
}
