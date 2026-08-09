using QuickCart.Domain;

namespace QuickCart.UnitTests;

/// <summary>
/// Shared fixtures for the domain tests: the "standard" SOLID cart ($60.00 subtotal)
/// and the standard pricer (SAVE10 / VIP / no-discount policies + 13% tax).
/// </summary>
internal static class TestData
{
    /// <summary>Standard cart: 2 x $25.00 + 1 x $10.00 = $60.00 subtotal.</summary>
    public static CartItem[] StandardCart() => new[]
    {
        new CartItem("SKU-A", 2, 25.00m),
        new CartItem("SKU-B", 1, 10.00m),
    };

    /// <summary>Standard pricer: SAVE10 (10%), VIP (15%), no-discount, and 13% tax.</summary>
    public static OrderPricer StandardPricer() => new(
        new IDiscountPolicy[]
        {
            new PercentageDiscountPolicy("SAVE10", 0.10m),
            new PercentageDiscountPolicy("VIP",    0.15m),
            new NoDiscountPolicy(),
        },
        new TaxCalculator(0.13m));
}
