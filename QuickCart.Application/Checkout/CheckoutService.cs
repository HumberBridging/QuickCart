using QuickCart.Domain;

namespace QuickCart.Application;

/// <summary>
/// Orchestrates a checkout. Depends only on abstractions, so stage 03 can:
///   - STUB IProductRepository to feed known prices (state assertion on the total),
///   - MOCK IPaymentGateway + IEmailSender and VERIFY they were called (behaviour),
///   - and prove the DECLINED path saves no order and sends no email.
/// </summary>
public sealed class CheckoutService
{
    private readonly IProductRepository _products;
    private readonly IOrderRepository _orders;
    private readonly IPaymentGateway _gateway;
    private readonly IEmailSender _email;
    private readonly OrderPricer _pricer;

    public CheckoutService(IProductRepository products, IOrderRepository orders, IPaymentGateway gateway, IEmailSender email, OrderPricer pricer)
    {
        _products = products;
        _orders = orders;
        _gateway = gateway;
        _email = email;
        _pricer = pricer;
    }

    public async Task<CheckoutResult> CheckoutAsync(CheckoutRequest request, CancellationToken ct = default)
    {
        if (request.Items is null || request.Items.Count == 0)
            return CheckoutResult.Failed("Cart is empty.");

        // 1. Validate the cart against the catalogue (stock + existence).
        var cartItems = new List<CartItem>();
        foreach (var line in request.Items)
        {
            if (line.Quantity <= 0)
                return CheckoutResult.Failed($"Quantity for {line.Sku} must be positive.");

            var product = await _products.GetBySkuAsync(line.Sku, ct);
            if (product is null)
                return CheckoutResult.Failed($"Unknown product: {line.Sku}.");

            if (!product.HasStockFor(line.Quantity))
                return CheckoutResult.Failed($"Not enough stock for {line.Sku}.");

            cartItems.Add(new CartItem(product.Sku, line.Quantity, product.UnitPrice));
        }

        // 2. Price it (pure domain logic).
        var price = _pricer.Price(cartItems, request.DiscountCode);

        // 3. Charge the external gateway.
        var payment = await _gateway.ChargeAsync(price.Total, request.PaymentReference, ct);
        if (!payment.Succeeded)
            return CheckoutResult.Failed($"Payment declined: {payment.Message}");

        // 4. Success: persist the order, decrement stock, send the confirmation.
        var order = Order.Create(request.CustomerEmail, cartItems, price);
        await _orders.SaveAsync(order, ct);

        foreach (var item in cartItems)
            await _products.DecrementStockAsync(item.Sku, item.Quantity, ct);

        await _email.SendConfirmationAsync(request.CustomerEmail, order, ct);

        return CheckoutResult.Success(order);
    }
}
