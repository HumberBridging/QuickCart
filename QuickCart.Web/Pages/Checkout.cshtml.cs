using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using QuickCart.Application;
using QuickCart.Web.Cart;

namespace QuickCart.Web.Pages;

public class CheckoutModel : PageModel
{
    private readonly CheckoutService _checkout;

    public CheckoutModel(CheckoutService checkout) => _checkout = checkout;

    [BindProperty]
    public string Email { get; set; } = "buyer@test.com";

    [BindProperty]
    public string PaymentReference { get; set; } = "OK";

    public string? DiscountCode { get; private set; }
    public string? Error { get; private set; }
    public bool CartEmpty { get; private set; }

    public void OnGet()
    {
        DiscountCode = CartStore.GetDiscountCode(HttpContext.Session);
        CartEmpty = CartStore.GetCart(HttpContext.Session).Count == 0;
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        var cart = CartStore.GetCart(HttpContext.Session);
        DiscountCode = CartStore.GetDiscountCode(HttpContext.Session);

        if (cart.Count == 0)
        {
            CartEmpty = true;
            Error = "Cart is empty.";
            return Page();
        }

        var request = new CheckoutRequest(
            cart.Select(c => new CheckoutLine(c.Sku, c.Quantity)).ToList(),
            Email,
            PaymentReference,
            DiscountCode);

        var result = await _checkout.CheckoutAsync(request, ct);

        if (!result.Succeeded)
        {
            // Failure: keep the cart so the customer can retry.
            Error = result.Error;
            return Page();
        }

        // Success: clear the cart and show the confirmation.
        CartStore.Clear(HttpContext.Session);
        return RedirectToPage("/Confirmation", new { orderId = result.Order!.Id });
    }
}
