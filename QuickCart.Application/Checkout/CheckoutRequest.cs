namespace QuickCart.Application;

public sealed record CheckoutLine(string Sku, int Quantity);

public sealed record CheckoutRequest(
    IReadOnlyList<CheckoutLine> Items,
    string CustomerEmail,
    string PaymentReference,
    string? DiscountCode = null);
