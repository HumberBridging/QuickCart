namespace QuickCart.Domain;

/// <summary>
/// The heart of the unit-testing lesson. Pure, no I/O:
/// subtotal -> discount (before tax) -> tax -> total. Given the SOLID cart
/// (2 x $25 + 1 x $10 = $60): none -> $67.80, SAVE10 -> $61.02, VIP -> $57.63.
/// </summary>
public sealed class OrderPricer
{
    private readonly IReadOnlyList<IDiscountPolicy> _policies;
    private readonly TaxCalculator _tax;

    public OrderPricer(IEnumerable<IDiscountPolicy> policies, TaxCalculator tax)
    {
        _policies = policies.ToList();
        _tax = tax;
    }

    public PriceBreakdown Price(IEnumerable<CartItem> items, string? discountCode)
    {
        var subtotal = Money.Round(items.Sum(i => i.LineTotal));

        // First policy that handles the code wins (one discount per order).
        var policy = _policies.FirstOrDefault(p => p.Handles(discountCode))
                     ?? new NoDiscountPolicy();
        var discount = policy.CalculateDiscount(subtotal);

        var taxable = subtotal - discount;   // discount BEFORE tax
        var tax = _tax.CalculateTax(taxable);
        var total = taxable + tax;

        return new PriceBreakdown(subtotal, discount, taxable, tax, total);
    }
}
