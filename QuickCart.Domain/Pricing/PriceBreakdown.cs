namespace QuickCart.Domain;

/// <summary>The full pricing story for an order, so tests can assert each step, not just the total.</summary>
public sealed record PriceBreakdown(decimal Subtotal, decimal Discount, decimal Taxable, decimal Tax, decimal Total);
