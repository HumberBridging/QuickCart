using QuickCart.Domain;

namespace QuickCart.Application;

public sealed record CheckoutResult(bool Succeeded, Order? Order = null, string? Error = null)
{
    public static CheckoutResult Success(Order order) => new(true, order);
    public static CheckoutResult Failed(string error) => new(false, Error: error);
}
