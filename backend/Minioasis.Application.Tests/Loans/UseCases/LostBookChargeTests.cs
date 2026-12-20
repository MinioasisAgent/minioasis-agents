using Minioasis.Application.Loans.UseCases;
using Minioasis.Application.Tests.Loans.TestDoubles;
using System.Globalization;
using Xunit;

namespace Minioasis.Application.Tests.Loans.UseCases;

public sealed class LostBookChargeTests
{
    [Theory]
    [InlineData("1", "1")]
    [InlineData("2", "2")]
    [InlineData("1.25", "1.25")]
    [InlineData("2.50", "2.50")]
    [InlineData("10", "10")]
    [InlineData("10.00", "10.00")]
    public void Rule_039_6_accepts_a_number_from_1_to_10_with_at_most_two_decimals(string text, string multiple)
    {
        Assert.True(LostBookCharge.TryCreate(text, out var charge));
        Assert.Equal(decimal.Parse(multiple, CultureInfo.InvariantCulture), charge.Multiple);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(" 2")]
    [InlineData("0")]
    [InlineData("0.99")]
    [InlineData("10.01")]
    [InlineData("11")]
    [InlineData("-2")]
    [InlineData("+2")]
    [InlineData("1.255")]
    [InlineData("2,5")]
    [InlineData("1e1")]
    [InlineData("two")]
    public void Rule_039_6_refuses_any_other_value(string? text)
    {
        Assert.False(LostBookCharge.TryCreate(text, out _));
    }

    [Theory]
    [InlineData("2", "45.90", "91.80")]
    [InlineData("1.5", "10.01", "15.02")]
    [InlineData("1.5", "10.03", "15.05")]
    [InlineData("3", "0.01", "0.03")]
    public void The_charge_is_the_price_times_the_multiple_rounded_to_two_decimals_halves_away_from_zero(
        string multiple,
        string price,
        string expected)
    {
        var charge = LostBookCharges.Of(multiple).For(decimal.Parse(price, CultureInfo.InvariantCulture));

        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), charge);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("-1")]
    public void A_copy_without_a_price_above_0_has_no_charge(string? price)
    {
        Assert.Null(LostBookCharges.Of().For(price is null ? null : decimal.Parse(price, CultureInfo.InvariantCulture)));
    }
}
