namespace QuickCart.Infrastructure.Persistence;

/// <summary>
/// EF persistence model for an order. Deliberately separate from the domain's
/// <c>Order</c> (which has a private ctor and value-object-ish shape): the database
/// schema does not have to be the domain model. The repository maps between them.
/// </summary>
public sealed class OrderRecord
{
    public Guid Id { get; set; }
    public string CustomerEmail { get; set; } = "";
    public decimal Subtotal { get; set; }
    public decimal Discount { get; set; }
    public decimal Tax { get; set; }
    public decimal Total { get; set; }
    public string Status { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }

    public List<OrderLineRecord> Lines { get; set; } = new();
}

/// <summary>EF persistence model for a single order line, owned by an <see cref="OrderRecord"/>.</summary>
public sealed class OrderLineRecord
{
    public int Id { get; set; }
    public string Sku { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}
