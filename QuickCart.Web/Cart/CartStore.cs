using System.Text.Json;

namespace QuickCart.Web.Cart;

/// <summary>One line in the session cart: a SKU and how many.</summary>
public sealed record CartLine(string Sku, int Quantity);

/// <summary>
/// Stores the cart (and the applied discount code) in <see cref="ISession"/> as JSON.
/// Keeps the pages thin and the cart server-side per browser session.
/// </summary>
public static class CartStore
{
    private const string CartKey = "cart";
    private const string DiscountKey = "discount";

    public static List<CartLine> GetCart(ISession session)
    {
        var json = session.GetString(CartKey);
        return string.IsNullOrEmpty(json)
            ? new List<CartLine>()
            : JsonSerializer.Deserialize<List<CartLine>>(json) ?? new List<CartLine>();
    }

    public static void SaveCart(ISession session, List<CartLine> cart) =>
        session.SetString(CartKey, JsonSerializer.Serialize(cart));

    public static void AddItem(ISession session, string sku, int quantity = 1)
    {
        var cart = GetCart(session);
        var existing = cart.FindIndex(l => l.Sku == sku);
        if (existing >= 0)
            cart[existing] = cart[existing] with { Quantity = cart[existing].Quantity + quantity };
        else
            cart.Add(new CartLine(sku, quantity));
        SaveCart(session, cart);
    }

    public static void RemoveItem(ISession session, string sku)
    {
        var cart = GetCart(session);
        cart.RemoveAll(l => l.Sku == sku);
        SaveCart(session, cart);
    }

    public static void Clear(ISession session)
    {
        session.Remove(CartKey);
        session.Remove(DiscountKey);
    }

    public static string? GetDiscountCode(ISession session) => session.GetString(DiscountKey);

    public static void SetDiscountCode(ISession session, string? code)
    {
        if (string.IsNullOrWhiteSpace(code))
            session.Remove(DiscountKey);
        else
            session.SetString(DiscountKey, code.Trim());
    }
}
