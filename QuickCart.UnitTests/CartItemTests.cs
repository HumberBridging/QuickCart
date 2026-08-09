using QuickCart.Domain;

namespace QuickCart.UnitTests;

public class CartItemTests
{
    [Theory]
    [InlineData(25.00, 2, 50.00)] // 2 x $25.00
    [InlineData(10.00, 1, 10.00)] // 1 x $10.00
    [InlineData(0.50,  3, 1.50)]  // 3 x $0.50
    public void CartItem_LineTotal_IsUnitPriceTimesQuantity(
        decimal unitPrice,
        int quantity,
        decimal expected)
    {
        // Arrange
        var item = new CartItem("SKU-A", quantity, unitPrice);

        // Act
        var lineTotal = item.LineTotal;

        // Assert
        Assert.Equal(expected, lineTotal);
    }
}
