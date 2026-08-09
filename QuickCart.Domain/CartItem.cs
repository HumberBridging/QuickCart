namespace QuickCart.Domain;

/// <summary>One line in a cart: a SKU, a quantity, and the price captured at add-time.</summary>
public sealed record CartItem(string Sku, int Quantity, decimal UnitPrice)
{
    public decimal LineTotal => UnitPrice * Quantity;
}
