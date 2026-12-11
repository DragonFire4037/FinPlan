using FinPlan.Services;
using Xunit;

namespace FinPlan.Tests;

/// <summary>Unit tests for <see cref="Money"/> — culture-stable $ formatting and parsing.</summary>
public class MoneyTests
{
    // ---------- Formatting ----------

    [Fact(DisplayName = "Fmt formats with $ and two decimals")]
    public void Fmt_Plain() => Assert.Equal("$1234.50", Money.Fmt(1234.5));

    [Fact(DisplayName = "Fmt formats negative amounts with leading minus")]
    public void Fmt_Negative() => Assert.Equal("-$1234.50", Money.Fmt(-1234.5));

    [Fact(DisplayName = "Fmt formats zero as $0.00")]
    public void Fmt_Zero() => Assert.Equal("$0.00", Money.Fmt(0));

    [Fact(DisplayName = "Fmt0 rounds to whole dollars")]
    public void Fmt0_Rounds() => Assert.Equal("$1235", Money.Fmt0(1234.567));

    [Fact(DisplayName = "Fmt0 rounds negative whole dollars")]
    public void Fmt0_Negative() => Assert.Equal("-$1235", Money.Fmt0(-1234.567));

    // ---------- Parsing ----------

    [Theory(DisplayName = "Parse accepts plain / prefixed / trimmed / negative input")]
    [InlineData("1234.56", 1234.56)]
    [InlineData("$1,234.56", 1234.56)]
    [InlineData("  42 ", 42.0)]
    [InlineData("-5.5", -5.5)]
    public void Parse_ValidInput(string input, double expected)
        => Assert.Equal(expected, Money.Parse(input)!.Value, precision: 9);

    [Theory(DisplayName = "Parse returns null for empty / null / garbage input")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    public void Parse_InvalidInput_ReturnsNull(string? input)
        => Assert.Null(Money.Parse(input));
}
