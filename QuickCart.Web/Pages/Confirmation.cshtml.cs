using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using QuickCart.Infrastructure.Persistence;

namespace QuickCart.Web.Pages;

public class ConfirmationModel : PageModel
{
    private readonly QuickCartDbContext _db;

    public ConfirmationModel(QuickCartDbContext db) => _db = db;

    public OrderRecord? Order { get; private set; }

    public async Task<IActionResult> OnGetAsync(Guid orderId)
    {
        Order = await _db.Orders
            .Include(o => o.Lines)
            .FirstOrDefaultAsync(o => o.Id == orderId);

        if (Order is null)
            return NotFound();

        return Page();
    }
}
