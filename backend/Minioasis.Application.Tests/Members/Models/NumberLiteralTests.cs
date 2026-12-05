using Minioasis.Application.Members.Models;
using System.Diagnostics;
using Xunit;

namespace Minioasis.Application.Tests.Members.Models;

/// <summary>
/// The guards of <see cref="NumberLiteral"/> against an exponent that is too large to compute with: each such number
/// is refused, as brief 004, part 3, says, and without computing a power of ten with it.
/// </summary>
public sealed class NumberLiteralTests
{
    private static readonly TimeSpan Fast = TimeSpan.FromSeconds(1);

    [Theory]
    [InlineData("1e11")]
    [InlineData("1e21")]
    [InlineData("3e999999999")]
    [InlineData("1e-999999999")]
    public void Refuses_a_whole_number_with_a_large_exponent_fast(string text)
    {
        var watch = Stopwatch.StartNew();

        Assert.False(NumberLiteral.TryReadWholeNumber(text, 0, int.MaxValue, out _));
        Assert.True(watch.Elapsed < Fast, $"{text} took {watch.Elapsed}.");
    }

    [Theory]
    [InlineData("1e11")]
    [InlineData("1e21")]
    [InlineData("3e999999999")]
    [InlineData("1e-999999999")]
    public void Refuses_an_amount_with_a_large_exponent_fast(string text)
    {
        var watch = Stopwatch.StartNew();

        Assert.False(NumberLiteral.TryReadAmount(text, 0m, 9999.99m, out _));
        Assert.True(watch.Elapsed < Fast, $"{text} took {watch.Elapsed}.");
    }

    [Theory]
    [InlineData("1e10", 0)]
    [InlineData("1e9", 1_000_000_000)]
    public void Reads_a_whole_number_at_the_largest_exponent_that_the_guard_lets_through(string text, int expected)
    {
        var read = NumberLiteral.TryReadWholeNumber(text, 0, int.MaxValue, out var value);

        Assert.Equal(expected != 0, read);
        Assert.Equal(expected, value);
    }

    [Fact]
    public void Refuses_an_exponent_of_ten_digits()
    {
        Assert.False(NumberLiteral.TryReadWholeNumber("1e1000000000", 0, int.MaxValue, out _));
        Assert.False(NumberLiteral.TryReadAmount("1e-1000000000", 0m, 9999.99m, out _));
    }

    [Theory]
    [InlineData("0e999999999999")]
    [InlineData("0.0e-99999999999")]
    public void Reads_zero_with_any_exponent_as_zero(string text)
    {
        Assert.True(NumberLiteral.TryReadWholeNumber(text, 0, 99, out var value));
        Assert.Equal(0, value);
    }
}
