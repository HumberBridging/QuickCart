namespace QuickCart.Domain;

public sealed class Product
{
    public string Sku { get; }
    public string Name { get; }
    public decimal UnitPrice { get; }
    public int Stock { get; private set; }

    public Product(string sku, string name, decimal unitPrice, int stock)
    {
        if (string.IsNullOrWhiteSpace(sku)) throw new ArgumentException("SKU is required.", nameof(sku));

        if (unitPrice <= 0m) throw new ArgumentOutOfRangeException(nameof(unitPrice), "Price must be positive.");

        if (stock < 0) throw new ArgumentOutOfRangeException(nameof(stock), "Stock cannot be negative.");

        Sku = sku;
        Name = name;
        UnitPrice = unitPrice;
        Stock = stock;
    }

    public bool HasStockFor(int quantity) => quantity > 0 && Stock >= quantity;

    public void RemoveStock(int quantity)
    {
        if (!HasStockFor(quantity))
            throw new InvalidOperationException($"Not enough stock for {Sku}.");
        Stock -= quantity;
    }
}
