using QuickCart.Domain;

namespace QuickCart.UnitTests;

public class DiscountPolicyTests
{
    [Theory]
    [InlineData("SAVE10", true)]  // exact match
    [InlineData("save10", true)]  // lower case
    [InlineData("Save10", true)]  // mixed case
    [InlineData("VIP",    false)] // different code
    [InlineData("",       false)] // empty
    public void PercentageDiscountPolicy_Handles_IsCaseInsensitive(string code, bool expected)
    {
        // Arrange
        var policy = new PercentageDiscountPolicy("SAVE10", 0.10m);

        // Act
        var handled = policy.Handles(code);

        // Assert
        Assert.Equal(expected, handled);
    }

    [Theory]
    [InlineData(0.10, 60.00, 6.00)] // 10% of 60
    [InlineData(0.15, 60.00, 9.00)] // 15% of 60
    [InlineData(0.10, 0.05,  0.01)] // 10% of 0.05 = 0.005 -> 0.01 (rounded)
    public void PercentageDiscountPolicy_CalculateDiscount_ReturnsRoundedPercentage(
        decimal percentage,
        decimal subtotal,
        decimal expected)
    {
        // Arrange
        var policy = new PercentageDiscountPolicy("SAVE10", percentage);

        // Act
        var discount = policy.CalculateDiscount(subtotal);

        // Assert
        Assert.Equal(expected, discount);
    }

    [Theory]
    [InlineData(null,     true)]  // null -> "no code"
    [InlineData("",       true)]  // empty -> "no code"
    [InlineData("   ",    true)]  // whitespace -> "no code"
    [InlineData("SAVE10", false)] // a real code -> not handled here
    public void NoDiscountPolicy_Handles_TrueOnlyForNullOrEmpty(string? code, bool expected)
    {
        // Arrange
        var policy = new NoDiscountPolicy();

        // Act
        var handled = policy.Handles(code);

        // Assert
        Assert.Equal(expected, handled);
    }

    [Fact]
    public void NoDiscountPolicy_CalculateDiscount_IsAlwaysZero()
    {
        // Arrange
        var policy = new NoDiscountPolicy();

        // Act
        var discount = policy.CalculateDiscount(60.00m);

        // Assert
        Assert.Equal(0m, discount);
    }
}
