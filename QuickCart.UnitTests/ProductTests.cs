using QuickCart.Domain;

namespace QuickCart.UnitTests;

public class ProductTests
{
    [Theory]
    [InlineData(5, 3, true)]  // enough stock
    [InlineData(5, 5, true)]  // exactly enough
    [InlineData(5, 6, false)] // not enough
    [InlineData(5, 0, false)] // zero quantity is never "in stock"
    public void Product_HasStockFor_ReflectsAvailability(int stock, int quantity, bool expected)
    {
        // Arrange
        var product = new Product("SKU-A", "Widget", 25.00m, stock);

        // Act
        var hasStock = product.HasStockFor(quantity);

        // Assert
        Assert.Equal(expected, hasStock);
    }

    [Fact]
    public void Product_RemoveStock_ReducesStock()
    {
        // Arrange
        var product = new Product("SKU-A", "Widget", 25.00m, 5);

        // Act
        product.RemoveStock(2);

        // Assert
        Assert.Equal(3, product.Stock);
    }

    [Fact]
    public void Product_RemoveStock_MoreThanAvailable_ThrowsInvalidOperationException()
    {
        // Arrange
        var product = new Product("SKU-A", "Widget", 25.00m, 5);

        // Act & Assert
        Assert.Throws<InvalidOperationException>(() => product.RemoveStock(6));
    }

    [Fact]
    public void Product_Constructor_EmptySku_ThrowsArgumentException()
    {
        // Arrange, Act & Assert
        Assert.Throws<ArgumentException>(() => new Product("", "Widget", 25.00m, 5));
    }

    [Theory]
    [InlineData(0)]  // zero price
    [InlineData(-1)] // negative price
    public void Product_Constructor_NonPositivePrice_ThrowsArgumentOutOfRangeException(decimal unitPrice)
    {
        // Arrange, Act & Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => new Product("SKU-A", "Widget", unitPrice, 5));
    }

    [Fact]
    public void Product_Constructor_NegativeStock_ThrowsArgumentOutOfRangeException()
    {
        // Arrange, Act & Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => new Product("SKU-A", "Widget", 25.00m, -1));
    }
}
