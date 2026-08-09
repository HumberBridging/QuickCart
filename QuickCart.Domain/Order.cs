namespace QuickCart.Domain;

public enum OrderStatus { Paid }

/// <summary>A placed order. Created only after a successful payment.</summary>
public sealed class Order
{
    public Guid Id { get; }
    public string CustomerEmail { get; }
    public IReadOnlyList<CartItem> Items { get; }
    public decimal Subtotal { get; }
    public decimal Discount { get; }
    public decimal Tax { get; }
    public decimal Total { get; }
    public OrderStatus Status { get; }
    public DateTimeOffset CreatedAt { get; }

    private Order(Guid id, string email, IReadOnlyList<CartItem> items, PriceBreakdown price)
    {
        Id = id;
        CustomerEmail = email;
        Items = items;
        Subtotal = price.Subtotal;
        Discount = price.Discount;
        Tax = price.Tax;
        Total = price.Total;
        Status = OrderStatus.Paid;
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public static Order Create(string email, IReadOnlyList<CartItem> items, PriceBreakdown price)
        => new(Guid.NewGuid(), email, items, price);
}
