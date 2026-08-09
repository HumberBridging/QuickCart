using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace QuickCart.E2ETests;

/// <summary>
/// Real-browser journeys through the Razor Pages checkout: browse -> add to cart ->
/// (discount) -> checkout -> confirmation. Every test resets to a 10/10, zero-order
/// baseline and runs in a fresh browser context (clean session), so they are independent.
/// Selectors are data-testid / ids only — never CSS classes or visible text.
/// </summary>
public sealed class CheckoutJourneyTests : IClassFixture<QuickCartAppFixture>
{
    private readonly QuickCartAppFixture _app;

    public CheckoutJourneyTests(QuickCartAppFixture app) => _app = app;

    // ---- 1. Happy path: SAVE10 -> 61.02 -------------------------------

    [Fact]
    public Task HappyPath_AddItems_ApplySave10_Checkout_ShowsConfirmationTotal6102() =>
        RunAsync(nameof(HappyPath_AddItems_ApplySave10_Checkout_ShowsConfirmationTotal6102), async page =>
        {
            await AddStandardCartAsync(page);

            // Apply SAVE10 on the cart page.
            await page.GotoAsync("/Cart");
            await page.Locator("#discount-code").FillAsync("SAVE10");
            await page.GetByTestId("apply-discount").ClickAsync();
            await page.GetByTestId("proceed-to-checkout").ClickAsync();

            // Pay successfully.
            await PlaceOrderAsync(page, paymentReference: "OK");

            // Confirmation.
            await Expect(page.GetByTestId("order-total")).ToContainTextAsync("61.02");
            await Expect(page.GetByTestId("order-id")).ToBeVisibleAsync();
            Assert.Contains("/Confirmation", page.Url);
        });

    // ---- 2. No discount -> 67.80 --------------------------------------

    [Fact]
    public Task NoDiscount_Checkout_ShowsTotal6780() =>
        RunAsync(nameof(NoDiscount_Checkout_ShowsTotal6780), async page =>
        {
            await AddStandardCartAsync(page);

            await page.GotoAsync("/Checkout");
            await PlaceOrderAsync(page, paymentReference: "OK");

            await Expect(page.GetByTestId("order-total")).ToContainTextAsync("67.80");
            await Expect(page.GetByTestId("order-id")).ToBeVisibleAsync();
        });

    // ---- 3. Declined payment: error, stay on /Checkout, no confirmation

    [Fact]
    public Task DeclinedPayment_ShowsError_StaysOnCheckout_NoConfirmation() =>
        RunAsync(nameof(DeclinedPayment_ShowsError_StaysOnCheckout_NoConfirmation), async page =>
        {
            await AddStandardCartAsync(page);

            await page.GotoAsync("/Checkout");
            await PlaceOrderAsync(page, paymentReference: "DECLINE");

            // Error is shown and mentions the decline.
            var error = page.GetByTestId("checkout-error");
            await Expect(error).ToBeVisibleAsync();
            await Expect(error).ToContainTextAsync("declined");

            // Still on /Checkout, and no confirmation was reached.
            Assert.Contains("/Checkout", page.Url);
            Assert.Equal(0, await page.GetByTestId("order-id").CountAsync());
        });

    // ---- 4. Empty cart cannot reach confirmation (guard) --------------

    [Fact]
    public Task EmptyCart_CannotReachConfirmation() =>
        RunAsync(nameof(EmptyCart_CannotReachConfirmation), async page =>
        {
            // Fresh session, straight to checkout with an empty cart.
            await page.GotoAsync("/Checkout");

            // The app's guard: with an empty cart the order form (place-order button) is not
            // rendered at all, so no order can be placed and no confirmation is reachable.
            Assert.Equal(0, await page.GetByTestId("checkout-button").CountAsync());
            Assert.Contains("/Checkout", page.Url);
            Assert.Equal(0, await page.GetByTestId("order-id").CountAsync());
        });

    // ---- 5. VIP -> 57.63 ----------------------------------------------

    [Fact]
    public Task DiscountVip_ShowsTotal5763() =>
        RunAsync(nameof(DiscountVip_ShowsTotal5763), async page =>
        {
            await AddStandardCartAsync(page);

            await page.GotoAsync("/Cart");
            await page.Locator("#discount-code").FillAsync("VIP");
            await page.GetByTestId("apply-discount").ClickAsync();
            await page.GetByTestId("proceed-to-checkout").ClickAsync();

            await PlaceOrderAsync(page, paymentReference: "OK");

            await Expect(page.GetByTestId("order-total")).ToContainTextAsync("57.63");
        });

    // ---- Shared journey steps -----------------------------------------

    /// <summary>Catalogue -> add 2x SKU-A + 1x SKU-B (subtotal $60.00).</summary>
    private static async Task AddStandardCartAsync(IPage page)
    {
        await page.GotoAsync("/");
        await page.GetByTestId("add-SKU-A").ClickAsync();
        await page.GetByTestId("add-SKU-A").ClickAsync();
        await page.GetByTestId("add-SKU-B").ClickAsync();
    }

    /// <summary>On /Checkout: fill the form and submit.</summary>
    private static async Task PlaceOrderAsync(IPage page, string paymentReference)
    {
        await page.Locator("#email").FillAsync("buyer@test.com");
        await page.Locator("#payment-reference").FillAsync(paymentReference);
        await page.GetByTestId("checkout-button").ClickAsync();
    }

    /// <summary>Reset baseline, run in a fresh page, and screenshot on failure.</summary>
    private async Task RunAsync(string testName, Func<IPage, Task> body)
    {
        await _app.ResetAsync();
        var page = await _app.NewPageAsync();
        try
        {
            await body(page);
        }
        catch
        {
            try
            {
                var dir = Path.Combine(AppContext.BaseDirectory, "test-artifacts");
                Directory.CreateDirectory(dir);
                await page.ScreenshotAsync(new PageScreenshotOptions
                {
                    Path = Path.Combine(dir, $"{testName}.png"),
                    FullPage = true,
                });
            }
            catch { /* screenshot is best-effort */ }
            throw;
        }
        finally
        {
            await page.Context.CloseAsync();
        }
    }
}
