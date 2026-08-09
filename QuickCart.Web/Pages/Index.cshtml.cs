using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using QuickCart.Domain;
using QuickCart.Infrastructure.Persistence;
using QuickCart.Web.Cart;

namespace QuickCart.Web.Pages;

public class IndexModel : PageModel
{
    private readonly QuickCartDbContext _db;

    public IndexModel(QuickCartDbContext db) => _db = db;

    public IReadOnlyList<Product> Products { get; private set; } = Array.Empty<Product>();
    public int CartCount { get; private set; }

    public async Task OnGetAsync()
    {
        Products = await _db.Products.OrderBy(p => p.Sku).ToListAsync();
        CartCount = CartStore.GetCart(HttpContext.Session).Sum(l => l.Quantity);
    }

    public IActionResult OnPostAdd(string sku)
    {
        CartStore.AddItem(HttpContext.Session, sku);
        return RedirectToPage();
    }
}
