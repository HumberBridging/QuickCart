namespace QuickCart.Domain;

/// <summary>N% off the subtotal. SAVE10 and VIP are the same rule shape, registered twice.</summary>
public sealed class PercentageDiscountPolicy : IDiscountPolicy
{
    private readonly string _code;
    private readonly decimal _percentage; // e.g. 0.10m for 10%

    public PercentageDiscountPolicy(string code, decimal percentage)
    {
        _code = code;
        _percentage = percentage;
    }

    public bool Handles(string? code) =>
        string.Equals(code, _code, StringComparison.OrdinalIgnoreCase);

    public decimal CalculateDiscount(decimal subtotal) =>
        Money.Round(subtotal * _percentage);
}
