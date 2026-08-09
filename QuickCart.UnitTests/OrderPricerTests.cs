using QuickCart.Domain;

namespace QuickCart.UnitTests;

public class OrderPricerTests
{
    [Theory]
    [InlineData(null,     0.00, 60.00, 7.80, 67.80)] // no code -> no discount
    [InlineData("",       0.00, 60.00, 7.80, 67.80)] // empty code -> no discount
    [InlineData("SAVE10", 6.00, 54.00, 7.02, 61.02)] // 10% off before tax
    [InlineData("VIP",    9.00, 51.00, 6.63, 57.63)] // 15% off before tax
    [InlineData("BOGUS",  0.00, 60.00, 7.80, 67.80)] // unknown code -> no discount
    public void Price_StandardCart_AppliesDiscountBeforeTax(
        string? code,
        decimal expectedDiscount,
        decimal expectedTaxable,
        decimal expectedTax,
        decimal expectedTotal)
    {
        // Arrange
        var pricer = TestData.StandardPricer();
        var cart = TestData.StandardCart();

        // Act
        var result = pricer.Price(cart, code);

        // Assert
        Assert.Equal(60.00m, result.Subtotal);
        Assert.Equal(expectedDiscount, result.Discount);
        Assert.Equal(expectedTaxable, result.Taxable);
        Assert.Equal(expectedTax, result.Tax);
        Assert.Equal(expectedTotal, result.Total);
    }

    [Fact]
    public void Price_EmptyCart_ReturnsAllZeros()
    {
        // Arrange
        var pricer = TestData.StandardPricer();
        var cart = Array.Empty<CartItem>();

        // Act
        var result = pricer.Price(cart, null);

        // Assert
        Assert.Equal(0m, result.Subtotal);
        Assert.Equal(0m, result.Discount);
        Assert.Equal(0m, result.Tax);
        Assert.Equal(0m, result.Total);
    }

    [Fact]
    public void Price_RoundsTaxHalfAwayFromZero()
    {
        // Arrange
        var pricer = TestData.StandardPricer();
        var cart = new[] { new CartItem("SKU-C", 1, 0.50m) };

        // Act
        var result = pricer.Price(cart, null);

        // Assert
        // 0.50 * 0.13 = 0.065 -> 0.07 (half away from zero; banker's rounding would give 0.06)
        Assert.Equal(0.07m, result.Tax);
        Assert.Equal(0.57m, result.Total);
    }
}
