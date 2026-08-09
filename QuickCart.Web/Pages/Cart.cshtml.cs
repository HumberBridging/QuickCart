using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using QuickCart.Domain;
using QuickCart.Infrastructure.Persistence;
using QuickCart.Web.Cart;

namespace QuickCart.Web.Pages;

public class CartModel : PageModel
{
    private readonly QuickCartDbContext _db;
    private readonly OrderPricer _pricer;

    public CartModel(QuickCartDbContext db, OrderPricer pricer)
    {
        _db = db;
        _pricer = pricer;
    }

    public sealed record Row(string Sku, string Name, decimal UnitPrice, int Quantity, decimal LineTotal);

    public IReadOnlyList<Row> Rows { get; private set; } = Array.Empty<Row>();
    public PriceBreakdown? Summary { get; private set; }
    public string? DiscountCode { get; private set; }

    public async Task OnGetAsync()
    {
        await BuildAsync();
    }

    public async Task<IActionResult> OnPostApplyDiscountAsync(string? discountCode)
    {
        CartStore.SetDiscountCode(HttpContext.Session, discountCode);
        return RedirectToPage();
    }

    public IActionResult OnPostRemove(string sku)
    {
        CartStore.RemoveItem(HttpContext.Session, sku);
        return RedirectToPage();
    }

    private async Task BuildAsync()
    {
        DiscountCode = CartStore.GetDiscountCode(HttpContext.Session);
        var cart = CartStore.GetCart(HttpContext.Session);
        if (cart.Count == 0)
            return;

        var skus = cart.Select(c => c.Sku).ToList();
        var products = await _db.Products
            .Where(p => skus.Contains(p.Sku))
            .ToDictionaryAsync(p => p.Sku);

        var rows = new List<Row>();
        var cartItems = new List<CartItem>();
        foreach (var line in cart)
        {
            if (!products.TryGetValue(line.Sku, out var product))
                continue;

            rows.Add(new Row(product.Sku, product.Name, product.UnitPrice, line.Quantity,
                product.UnitPrice * line.Quantity));
            cartItems.Add(new CartItem(product.Sku, line.Quantity, product.UnitPrice));
        }

        Rows = rows;
        if (cartItems.Count > 0)
            Summary = _pricer.Price(cartItems, DiscountCode);
    }
}
